using Mnemo.Application.Documents;
using Mnemo.Infrastructure.Documents;

namespace Mnemo.UnitTests.Documents;

public sealed class MarkdownTests
{
    private readonly MarkdownParser _parser = new();
    private readonly DocumentNormalizer _normalizer = new(new MarkdownParser());

    [Fact]
    public void Parse_ExtractsMetadataAndHeadings()
    {
        const string markdown = """
            ---
            title: Транзакции SQLite
            author: Veronica
            category: Базы данных
            tags: [SQL, SQLite]
            ---
            # Введение
            Транзакции и **блокировки**.

            ## Код
            ```sql
            BEGIN;
            ```
            """;

        var parsed = _parser.Parse(markdown);

        Assert.Equal("Транзакции SQLite", parsed.Title);
        Assert.Equal("Veronica", parsed.Author);
        Assert.Equal("Базы данных", parsed.Category);
        Assert.Equal(new[] { "SQL", "SQLite" }, parsed.Tags);
        Assert.Equal(new[] { "Введение", "Код" }, parsed.Headings);
        Assert.Contains("блокировки", parsed.PlainText);
        Assert.Contains("BEGIN", parsed.PlainText);
        Assert.DoesNotContain("category:", parsed.PlainText);
    }

    [Fact]
    public void Normalize_UsesFirstHeadingAndDeduplicatesTags()
    {
        const string markdown = "# Документ\nСодержимое.";
        var normalized = _normalizer.Normalize(new DocumentInput(markdown, "sample.md", Tags: [" C# ", "c#", "SQL"]));

        Assert.Equal("Документ", normalized.Title);
        Assert.Equal(new[] { "C#", "SQL" }, normalized.Tags);
        Assert.Equal(markdown, normalized.Markdown);
    }

    [Fact]
    public void Normalize_UsesOnlyBaseNameAsFallback()
    {
        var normalized = _normalizer.Normalize(new DocumentInput("Документ без заголовка.", @"..\notes\test.md"));
        Assert.Equal("test", normalized.Title);
    }

    [Theory]
    [InlineData("")]
    [InlineData("  ")]
    [InlineData("\0")]
    [InlineData("---\ntitle: не закрыто")]
    [InlineData("---\ntitle: [bad,\n---\nтекст")]
    [InlineData("---\ntitle: a\ntitle: b\n---\nтекст")]
    [InlineData("---\ntitle: &a test\nauthor: *a\n---\nтекст")]
    public void Normalize_RejectsInvalidInput(string markdown)
    {
        Assert.Throws<DocumentValidationException>(() => _normalizer.Normalize(new DocumentInput(markdown)));
    }

    [Fact]
    public void Normalize_RejectsUnsupportedExtension()
    {
        Assert.Throws<DocumentValidationException>(() =>
            _normalizer.Normalize(new DocumentInput("Документ", "note.exe")));
    }

    [Fact]
    public void Normalize_EnforcesByteLimit()
    {
        var markdown = new string('я', DocumentNormalizer.MaxMarkdownBytes / 2 + 1);
        Assert.Throws<DocumentTooLargeException>(() => _normalizer.Normalize(new DocumentInput(markdown)));
    }
}
