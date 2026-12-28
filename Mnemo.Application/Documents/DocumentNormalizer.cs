using System.Text;
using System.Text.RegularExpressions;

namespace Mnemo.Application.Documents;

public sealed class DocumentNormalizer(IDocumentParser parser)
{
    public const int MaxMarkdownBytes = 1_048_576;
    public const int MaxTitleLength = 200;
    public const int MaxMetadataLength = 100;
    public const int MaxTags = 30;

    private static readonly UTF8Encoding StrictUtf8 = new(false, true);

    public NormalizedDocument Normalize(DocumentInput input)
    {
        ArgumentNullException.ThrowIfNull(input);
        ValidateMarkdown(input.Markdown);

        if (input.FileName is { Length: > 0 } name &&
            !name.EndsWith(".md", StringComparison.OrdinalIgnoreCase) &&
            !name.EndsWith(".markdown", StringComparison.OrdinalIgnoreCase))
            throw new DocumentValidationException("Поддерживаются только файлы .md и .markdown.");

        var parsed = parser.Parse(input.Markdown);
        var title = NormalizeOptional(input.Title ?? parsed.Title, MaxTitleLength, "Заголовок");
        title ??= NormalizeOptional(FileTitle(input.FileName), MaxTitleLength, "Заголовок");
        title ??= "Без названия";

        var author = NormalizeOptional(input.Author ?? parsed.Author, MaxMetadataLength, "Автор");
        var category = NormalizeOptional(input.Category ?? parsed.Category, MaxMetadataLength, "Категория");

        var rawTags = input.Tags ?? parsed.Tags;
        if (rawTags.Count > MaxTags)
            throw new DocumentValidationException($"Допустимо не более {MaxTags} тегов.");

        var tags = rawTags.Select(tag => NormalizeOptional(tag, MaxMetadataLength, "Тег"))
            .Where(tag => tag is not null)
            .Select(tag => tag!)
            .DistinctBy(NormalizeKey)
            .ToArray();

        var plainText = parsed.PlainText.Replace("\r\n", "\n").Replace('\r', '\n').Trim();
        if (string.IsNullOrWhiteSpace(plainText))
            throw new DocumentValidationException("Документ не содержит индексируемого текста.");

        return new NormalizedDocument(input.Markdown, plainText, title, author, category, tags);
    }

    public static string NormalizeKey(string value) =>
        Regex.Replace(value.Normalize(NormalizationForm.FormKC).Trim(), @"\s+", " ").ToLowerInvariant();

    private static void ValidateMarkdown(string? markdown)
    {
        if (string.IsNullOrWhiteSpace(markdown))
            throw new DocumentValidationException("Markdown-документ пуст.");

        int bytes;
        try
        {
            bytes = StrictUtf8.GetByteCount(markdown);
        }
        catch (EncoderFallbackException)
        {
            throw new DocumentValidationException("Документ содержит некорректный Unicode.");
        }

        if (bytes > MaxMarkdownBytes)
            throw new DocumentTooLargeException($"Размер Markdown превышает {MaxMarkdownBytes} байт.");

        if (markdown.Any(c => char.IsControl(c) && c is not '\t' and not '\r' and not '\n'))
            throw new DocumentValidationException("Документ содержит недопустимые управляющие символы.");
    }

    private static string? NormalizeOptional(string? value, int maxLength, string field)
    {
        if (string.IsNullOrWhiteSpace(value))
            return null;

        var normalized = Regex.Replace(value.Normalize(NormalizationForm.FormKC).Trim(), @"\s+", " ");
        if (normalized.Length > maxLength || normalized.Any(char.IsControl))
            throw new DocumentValidationException($"{field}: недопустимое значение или длина более {maxLength} символов.");

        return normalized;
    }

    private static string? FileTitle(string? name)
    {
        if (string.IsNullOrWhiteSpace(name))
            return null;

        // имя используется только как метаданные, а не для доступа к файловой системе
        return Path.GetFileNameWithoutExtension(name.Replace('\\', '/'));
    }
}
