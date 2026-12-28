namespace Mnemo.Application.Search;

public sealed record SearchRequest(string Query, string? Category = null, string? Tag = null, string? Author = null,
    DateTimeOffset? From = null, DateTimeOffset? To = null, string Sort = "relevance", int Page = 1, int PageSize = 20);

public sealed record SearchSpec(IReadOnlyList<string> Terms, string? Category, string? Tag, string? Author,
    DateTimeOffset? From, DateTimeOffset? To, string Sort, int Page, int PageSize);

public sealed record TextMatch(int Start, int Length);

public sealed record SearchHit(Guid DocumentId, Guid VersionId, int Version, string Title, string? Author,
    string? Category, IReadOnlyList<string> Tags, double Score, DateTimeOffset UpdatedAt,
    string Snippet, IReadOnlyList<TextMatch> Matches);

public sealed record SearchPage(IReadOnlyList<SearchHit> Items, int Total, int Page, int PageSize,
    long Revision, string Scorer, bool CacheHit = false);

public interface ISearchStore
{
    Task<long> GetRevisionAsync(CancellationToken cancellationToken);
    Task<SearchPage> SearchAsync(SearchSpec spec, CancellationToken cancellationToken);
    Task RebuildAsync(bool force, CancellationToken cancellationToken);
}
