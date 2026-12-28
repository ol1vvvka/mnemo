namespace Mnemo.Infrastructure.Persistence;

public sealed class SearchDocumentIndex
{
    private SearchDocumentIndex() { }

    public SearchDocumentIndex(Guid versionId, int tokenCount, string[] lexemes)
    {
        VersionId = versionId;
        TokenCount = tokenCount;
        Lexemes = lexemes;
    }

    public Guid VersionId { get; private set; }
    public int TokenCount { get; private set; }
    public string[] Lexemes { get; private set; } = [];
}

public sealed class SearchTerm
{
    private SearchTerm() { }

    public SearchTerm(Guid versionId, string term, int frequency)
    {
        VersionId = versionId;
        Term = term;
        Frequency = frequency;
    }

    public Guid VersionId { get; private set; }
    public string Term { get; private set; } = null!;
    public int Frequency { get; private set; }
}
