namespace Mnemo.Application.Documents;

public sealed record DocumentDetails(Guid Id, Guid VersionId, int Version, bool IsCurrent, string Title,
    string? Author, string? Category, IReadOnlyList<string> Tags, string Markdown, string PlainText,
    DateTimeOffset CreatedAt, DateTimeOffset UpdatedAt, DateTimeOffset VersionCreatedAt);

public sealed record DocumentSummary(Guid Id, int Version, string Title, string? Author, string? Category,
    IReadOnlyList<string> Tags, DateTimeOffset UpdatedAt);

public sealed record DocumentVersionSummary(Guid VersionId, int Number, bool IsCurrent, DateTimeOffset CreatedAt);

public sealed record DocumentFilter(string? Category = null, string? Tag = null, string? Author = null,
    int Page = 1, int PageSize = 20);

public sealed record PageResult<T>(IReadOnlyList<T> Items, int Total, int Page, int PageSize);

public interface IDocumentStore
{
    Task<DocumentDetails> CreateAsync(NormalizedDocument input, CancellationToken cancellationToken);
    Task<DocumentDetails> UpdateAsync(Guid id, int expectedVersion, NormalizedDocument input, CancellationToken cancellationToken);
    Task DeleteAsync(Guid id, CancellationToken cancellationToken);
    Task<DocumentDetails> GetAsync(Guid id, int? version, CancellationToken cancellationToken);
    Task<PageResult<DocumentSummary>> ListAsync(DocumentFilter filter, CancellationToken cancellationToken);
    Task<IReadOnlyList<DocumentVersionSummary>> GetVersionsAsync(Guid id, CancellationToken cancellationToken);
    Task<IReadOnlyList<string>> GetCategoriesAsync(CancellationToken cancellationToken);
    Task<IReadOnlyList<string>> GetTagsAsync(CancellationToken cancellationToken);
}
