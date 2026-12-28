using Markdig;
using Markdig.Syntax;
using Markdig.Syntax.Inlines;
using Mnemo.Application.Documents;
using YamlDotNet.Core;
using YamlDotNet.Core.Events;
using YamlDotNet.Serialization;
using YamlDotNet.Serialization.NamingConventions;

namespace Mnemo.Infrastructure.Documents;

public sealed class MarkdownParser : IDocumentParser
{
    private const int MaxFrontMatterLength = 16_384;
    private static readonly MarkdownPipeline Pipeline = new MarkdownPipelineBuilder()
        .UseAdvancedExtensions()
        .DisableHtml()
        .Build();

    private static readonly IDeserializer MetadataDeserializer = new DeserializerBuilder()
        .WithNamingConvention(CamelCaseNamingConvention.Instance)
        .WithDuplicateKeyChecking()
        .Build();

    public ParsedMarkdown Parse(string markdown)
    {
        ArgumentNullException.ThrowIfNull(markdown);
        var (body, metadata) = ReadFrontMatter(markdown);
        var document = Markdown.Parse(body, Pipeline);

        var headings = document.Descendants<HeadingBlock>()
            .Select(HeadingText)
            .Where(text => !string.IsNullOrWhiteSpace(text))
            .ToArray();

        return new ParsedMarkdown(Markdown.ToPlainText(body, Pipeline),
            metadata.Title ?? headings.FirstOrDefault(), metadata.Author, metadata.Category,
            metadata.Tags ?? [], headings);
    }

    private static string HeadingText(HeadingBlock heading)
    {
        if (heading.Inline is null)
            return string.Empty;

        return string.Concat(heading.Inline.Descendants().Select(inline => inline switch
        {
            LiteralInline literal => literal.Content.ToString(),
            CodeInline code => code.Content,
            LineBreakInline => " ",
            _ => string.Empty
        })).Trim();
    }

    private static (string Body, FrontMatter Metadata) ReadFrontMatter(string markdown)
    {
        var normalized = markdown.TrimStart('\uFEFF').Replace("\r\n", "\n").Replace('\r', '\n');
        var lines = normalized.Split('\n');

        if (lines[0].Trim() != "---")
            return (normalized, new FrontMatter());

        var end = Array.FindIndex(lines, 1, line => line.Trim() == "---");
        if (end < 0)
            throw new DocumentValidationException("Не закрыт блок YAML front matter.");

        var yaml = string.Join('\n', lines[1..end]);
        if (yaml.Length > MaxFrontMatterLength)
            throw new DocumentValidationException("Блок метаданных слишком большой.");

        if (string.IsNullOrWhiteSpace(yaml))
            return (string.Join('\n', lines[(end + 1)..]), new FrontMatter());

        try
        {
            var parser = new Parser(new StringReader(yaml));
            while (parser.MoveNext())
            {
                if (parser.Current is AnchorAlias || parser.Current is NodeEvent node && !node.Anchor.IsEmpty)
                    throw new DocumentValidationException("Якоря и псевдонимы YAML не поддерживаются.");
            }

            var metadata = MetadataDeserializer.Deserialize<FrontMatter>(yaml) ?? new FrontMatter();
            return (string.Join('\n', lines[(end + 1)..]), metadata);
        }
        catch (YamlException)
        {
            throw new DocumentValidationException("Метаданные YAML имеют неверную структуру.");
        }
    }

    public sealed class FrontMatter
    {
        public string? Title { get; set; }
        public string? Author { get; set; }
        public string? Category { get; set; }
        public string[]? Tags { get; set; }
    }
}
