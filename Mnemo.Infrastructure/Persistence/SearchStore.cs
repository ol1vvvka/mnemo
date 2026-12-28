using System.Data;
using Microsoft.EntityFrameworkCore;
using Mnemo.Application.Search;
using NpgsqlTypes;

namespace Mnemo.Infrastructure.Persistence;

public sealed class SearchStore(MnemoDbContext db, SearchIndexer indexer, IRelevanceScorer scorer,
    SnippetBuilder snippets) : ISearchStore
{
    public async Task<long> GetRevisionAsync(CancellationToken cancellationToken)
    {
        await RebuildAsync(false, cancellationToken);
        return await db.CorpusStates.AsNoTracking().Select(s => s.Revision).SingleAsync(cancellationToken);
    }

    public async Task RebuildAsync(bool force, CancellationToken cancellationToken)
    {
        if (!force && await db.CorpusStates.AsNoTracking().AnyAsync(
                s => s.IndexVersion == SearchIndexer.CurrentIndexVersion, cancellationToken))
            return;

        await using var tx = await db.Database.BeginTransactionAsync(cancellationToken);
        var rows = await db.CorpusStates.FromSqlRaw("SELECT * FROM corpus_state WHERE \"Id\" = 1 FOR UPDATE")
            .ToListAsync(cancellationToken);
        var corpus = rows.Single();

        if (!force && corpus.IndexVersion == SearchIndexer.CurrentIndexVersion)
        {
            await tx.CommitAsync(cancellationToken);
            return;
        }

        // перестраиваются только производные данные, исходники и версии остаются неизменными
        await db.SearchIndexes.ExecuteDeleteAsync(cancellationToken);

        var current = await (from document in db.Documents.AsNoTracking()
            join version in db.Versions.AsNoTracking() on document.CurrentVersionId equals (Guid?)version.Id
            select version).ToListAsync(cancellationToken);

        foreach (var version in current)
            indexer.Add(version);

        corpus.MarkIndex(SearchIndexer.CurrentIndexVersion);
        await db.SaveChangesAsync(cancellationToken);
        await tx.CommitAsync(cancellationToken);
    }

    public async Task<SearchPage> SearchAsync(SearchSpec spec, CancellationToken cancellationToken)
    {
        await RebuildAsync(false, cancellationToken);
        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.RepeatableRead, cancellationToken);
        var revision = await db.CorpusStates.AsNoTracking().Select(s => s.Revision).SingleAsync(cancellationToken);
        var terms = spec.Terms.ToArray();

        var active =
            from d in db.Documents.AsNoTracking()
            join v in db.Versions.AsNoTracking() on d.CurrentVersionId equals (Guid?)v.Id
            join i in db.SearchIndexes.AsNoTracking() on v.Id equals i.VersionId
            select new { Document = d, Version = v, Index = i };

        var count = await active.CountAsync(cancellationToken);
        if (count == 0)
        {
            await tx.CommitAsync(cancellationToken);
            return new SearchPage([], 0, spec.Page, spec.PageSize, revision, scorer.Name);
        }

        var totalLength = await active.SumAsync(row => (long)row.Index.TokenCount, cancellationToken);
        var df = await (from row in active
            join term in db.SearchTerms.AsNoTracking() on row.Index.VersionId equals term.VersionId
            where terms.Contains(term.Term)
            group term by term.Term into termGroup
            select new { Term = termGroup.Key, Count = termGroup.Count() })
            .ToDictionaryAsync(x => x.Term, x => x.Count, cancellationToken);

        var stats = new CorpusStatistics(count, (double)totalLength / count, df);
        // термины состоят только из нормализованных букв и цифр; пользовательский текст не является tsquery
        var tsQuery = string.Join(" | ", terms);
        var candidates = active.Where(row => EF.Property<NpgsqlTsVector>(row.Index, "SearchVector")
            .Matches(EF.Functions.ToTsQuery("simple", tsQuery)));

        if (spec.Category is { } category)
            candidates = candidates.Where(row => db.Categories.Any(c => c.Id == row.Version.CategoryId && c.NormalizedName == category));
        if (spec.Tag is { } filterTag)
            candidates = candidates.Where(row => db.VersionTags.Any(link =>
                link.VersionId == row.Version.Id && db.Tags.Any(t => t.Id == link.TagId && t.NormalizedName == filterTag)));
        if (spec.Author is { } author)
            candidates = candidates.Where(row => row.Version.Author != null && row.Version.Author.ToLower() == author);
        if (spec.From is { } from)
            candidates = candidates.Where(row => row.Document.UpdatedAt >= from);
        if (spec.To is { } to)
            candidates = candidates.Where(row => row.Document.UpdatedAt < to);

        var rows = await candidates.Select(row => new Candidate(row.Document.Id, row.Version.Id,
            row.Version.Number, row.Version.Title, row.Version.Author, row.Version.CategoryId,
            row.Document.UpdatedAt, row.Index.TokenCount)).ToListAsync(cancellationToken);
        var candidateIds = rows.Select(row => row.VersionId).ToArray();

        var frequencies = await db.SearchTerms.AsNoTracking()
            .Where(term => candidateIds.Contains(term.VersionId) && terms.Contains(term.Term))
            .ToListAsync(cancellationToken);
        var byVersion = frequencies.ToLookup(term => term.VersionId);
        var scored = rows.Select(row => new Scored(row, scorer.Score(terms,
            new TokenizedText(row.TokenCount, byVersion[row.VersionId].ToDictionary(t => t.Term, t => t.Frequency)), stats)))
            .Where(row => row.Score > 0).ToArray();

        var ordered = spec.Sort switch
        {
            "updated" => scored.OrderByDescending(row => row.Candidate.UpdatedAt).ThenByDescending(row => row.Score),
            "title" => scored.OrderBy(row => row.Candidate.Title, StringComparer.OrdinalIgnoreCase).ThenByDescending(row => row.Score),
            _ => scored.OrderByDescending(row => row.Score)
        };

        var page = ordered.ThenBy(row => row.Candidate.DocumentId)
            .Skip((spec.Page - 1) * spec.PageSize).Take(spec.PageSize).ToArray();

        var ids = page.Select(row => row.Candidate.VersionId).ToArray();
        var text = await db.Versions.AsNoTracking().Where(v => ids.Contains(v.Id))
            .Select(v => new { v.Id, v.PlainText })
            .ToDictionaryAsync(v => v.Id, v => v.PlainText, cancellationToken);
        var categoryIds = page.Select(row => row.Candidate.CategoryId).OfType<Guid>().Distinct().ToArray();
        var categories = await db.Categories.AsNoTracking().Where(c => categoryIds.Contains(c.Id))
            .ToDictionaryAsync(c => c.Id, c => c.Name, cancellationToken);
        var tagRows = await (from link in db.VersionTags.AsNoTracking()
            join tag in db.Tags.AsNoTracking() on link.TagId equals tag.Id
            where ids.Contains(link.VersionId)
            orderby tag.NormalizedName
            select new { link.VersionId, tag.Name }).ToListAsync(cancellationToken);
        var tags = tagRows.ToLookup(row => row.VersionId, row => row.Name);

        var items = page.Select(row =>
        {
            var c = row.Candidate;
            var snippet = snippets.Build(text[c.VersionId], c.Title, terms);
            return new SearchHit(c.DocumentId, c.VersionId, c.Number, c.Title, c.Author,
                c.CategoryId is { } id ? categories.GetValueOrDefault(id) : null, tags[c.VersionId].ToArray(),
                row.Score, c.UpdatedAt, snippet.Text, snippet.Matches);
        }).ToArray();

        await tx.CommitAsync(cancellationToken);
        return new SearchPage(items, scored.Length, spec.Page, spec.PageSize, revision, scorer.Name);
    }

    private sealed record Candidate(Guid DocumentId, Guid VersionId, int Number, string Title, string? Author,
        Guid? CategoryId, DateTimeOffset UpdatedAt, int TokenCount);

    private sealed record Scored(Candidate Candidate, double Score);
}
