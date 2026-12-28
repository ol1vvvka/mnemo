namespace Mnemo.Application.Documents;

public sealed record DocumentInput(string Markdown, string? FileName = null, string? Title = null,
    string? Author = null, string? Category = null, IReadOnlyList<string>? Tags = null);

public sealed record ParsedMarkdown(string PlainText, string? Title, string? Author, string? Category,
    IReadOnlyList<string> Tags, IReadOnlyList<string> Headings);

public sealed record NormalizedDocument(string Markdown, string PlainText, string Title, string? Author,
    string? Category, IReadOnlyList<string> Tags);
