using Mnemo.Application.Documents;

namespace Mnemo.Application.Search;

public sealed class SearchService(SearchTokenizer tokenizer, ISearchStore store, ISearchCache cache, IRelevanceScorer scorer)
{
    public async Task<SearchPage> SearchAsync(SearchRequest request, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(request.Query) || request.Query.Length > 300)
            throw new DocumentValidationException("Запрос должен содержать от 1 до 300 символов.");
        if (request.Page is < 1 or > 100_000 || request.PageSize is < 1 or > 100)
            throw new DocumentValidationException("Недопустимый размер или номер страницы.");

        var sort = request.Sort?.ToLowerInvariant();
        if (sort is not ("relevance" or "updated" or "title"))
            throw new DocumentValidationException("Допустимая сортировка: relevance, updated, title.");

        var terms = tokenizer.Tokenize(request.Query).Select(t => t.Term).Distinct(StringComparer.Ordinal)
            .Order(StringComparer.Ordinal).ToArray();
        if (terms.Length is < 1 or > 32)
            throw new DocumentValidationException("Запрос должен содержать от 1 до 32 уникальных терминов.");

        if (request.From is { } from && request.To is { } to && from >= to)
            throw new DocumentValidationException("Начало периода должно быть раньше окончания.");

        var spec = new SearchSpec(terms, Key(request.Category), Key(request.Tag), Key(request.Author),
            request.From?.ToUniversalTime(), request.To?.ToUniversalTime(), sort, request.Page, request.PageSize);

        var revision = await store.GetRevisionAsync(cancellationToken);
        var key = SearchCacheKey.Create(spec, revision, scorer.Name);
        var cached = await cache.GetAsync(key, cancellationToken);
        if (cached is not null && cached.Revision == revision && cached.Scorer == scorer.Name)
            return cached with { CacheHit = true };

        var result = await store.SearchAsync(spec, cancellationToken);
        // результат может относиться к более новой ревизии, чем первоначальный cache miss
        await cache.SetAsync(SearchCacheKey.Create(spec, result.Revision, result.Scorer), result, cancellationToken);
        return result;
    }

    private static string? Key(string? value) =>
        string.IsNullOrWhiteSpace(value) ? null : DocumentNormalizer.NormalizeKey(value);
}
