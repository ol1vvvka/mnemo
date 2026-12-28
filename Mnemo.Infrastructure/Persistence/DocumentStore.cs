using Microsoft.EntityFrameworkCore;
using Mnemo.Application.Documents;
using Mnemo.Domain.Documents;

namespace Mnemo.Infrastructure.Persistence;

public sealed class DocumentStore(MnemoDbContext db, TimeProvider clock, SearchIndexer indexer) : IDocumentStore
{
    public async Task<DocumentDetails> CreateAsync(NormalizedDocument input, CancellationToken cancellationToken)
    {
        await using var tx = await db.Database.BeginTransactionAsync(cancellationToken);
        var corpus = await LockCorpusAsync(cancellationToken);

        var document = new Document(Guid.NewGuid(), clock.GetUtcNow());
        db.Documents.Add(document);
        await db.SaveChangesAsync(cancellationToken);

        var version = await AddVersionAsync(document, input, cancellationToken);
        document.Advance(version);
        corpus.Advance();
        await db.SaveChangesAsync(cancellationToken);

        var result = await DetailsAsync(document, version, cancellationToken);
        await tx.CommitAsync(cancellationToken);
        return result;
    }

    public async Task<DocumentDetails> UpdateAsync(Guid id, int expectedVersion, NormalizedDocument input,
        CancellationToken cancellationToken)
    {
        await using var tx = await db.Database.BeginTransactionAsync(cancellationToken);
        var corpus = await LockCorpusAsync(cancellationToken);
        var document = await FindAsync(id, cancellationToken);

        if (document.CurrentVersionNumber != expectedVersion)
            throw new DocumentConflictException("Текущая версия документа изменилась.");
        if (document.CurrentVersionId is { } oldVersion)
            await db.SearchIndexes.Where(i => i.VersionId == oldVersion).ExecuteDeleteAsync(cancellationToken);

        var version = await AddVersionAsync(document, input, cancellationToken);
        document.Advance(version);
        corpus.Advance();
        await db.SaveChangesAsync(cancellationToken);

        var result = await DetailsAsync(document, version, cancellationToken);
        await tx.CommitAsync(cancellationToken);
        return result;
    }

    public async Task DeleteAsync(Guid id, CancellationToken cancellationToken)
    {
        await using var tx = await db.Database.BeginTransactionAsync(cancellationToken);
        var corpus = await LockCorpusAsync(cancellationToken);
        var document = await FindAsync(id, cancellationToken);

        // снимаем ссылку на текущую версию внутри транзакции перед каскадным удалением
        db.Entry(document).Property(d => d.CurrentVersionId).CurrentValue = null;
        await db.SaveChangesAsync(cancellationToken);
        db.Documents.Remove(document);
        corpus.Advance();
        await db.SaveChangesAsync(cancellationToken);
        await tx.CommitAsync(cancellationToken);
    }

    public async Task<DocumentDetails> GetAsync(Guid id, int? version, CancellationToken cancellationToken)
    {
        var document = await db.Documents.AsNoTracking().SingleOrDefaultAsync(d => d.Id == id, cancellationToken)
            ?? throw new DocumentNotFoundException(id);
        var number = version ?? document.CurrentVersionNumber;

        var found = await db.Versions.AsNoTracking().Include(v => v.Tags)
            .SingleOrDefaultAsync(v => v.DocumentId == id && v.Number == number, cancellationToken)
            ?? throw new DocumentNotFoundException(id);

        return await DetailsAsync(document, found, cancellationToken);
    }

    public async Task<PageResult<DocumentSummary>> ListAsync(DocumentFilter filter, CancellationToken cancellationToken)
    {
        var query =
            from d in db.Documents.AsNoTracking()
            join v in db.Versions.AsNoTracking() on d.CurrentVersionId equals (Guid?)v.Id
            select new { Document = d, Version = v };

        if (!string.IsNullOrWhiteSpace(filter.Category))
        {
            var key = DocumentNormalizer.NormalizeKey(filter.Category);
            query = query.Where(row => db.Categories.Any(c => c.Id == row.Version.CategoryId && c.NormalizedName == key));
        }

        if (!string.IsNullOrWhiteSpace(filter.Tag))
        {
            var key = DocumentNormalizer.NormalizeKey(filter.Tag);
            query = query.Where(row => db.VersionTags.Any(link =>
                link.VersionId == row.Version.Id && db.Tags.Any(t => t.Id == link.TagId && t.NormalizedName == key)));
        }

        if (!string.IsNullOrWhiteSpace(filter.Author))
        {
            var key = filter.Author.Trim().ToLowerInvariant();
            query = query.Where(row => row.Version.Author != null && row.Version.Author.ToLower() == key);
        }

        var total = await query.CountAsync(cancellationToken);
        var rows = await query.OrderByDescending(row => row.Document.UpdatedAt).ThenBy(row => row.Document.Id)
            .Skip((filter.Page - 1) * filter.PageSize).Take(filter.PageSize)
            .Select(row => new { row.Document.Id, row.Document.UpdatedAt, VersionId = row.Version.Id,
                row.Version.Number, row.Version.Title, row.Version.Author, row.Version.CategoryId })
            .ToListAsync(cancellationToken);

        var versionIds = rows.Select(row => row.VersionId).ToArray();
        var categoryIds = rows.Select(row => row.CategoryId).OfType<Guid>().Distinct().ToArray();
        var categories = await db.Categories.AsNoTracking().Where(c => categoryIds.Contains(c.Id))
            .ToDictionaryAsync(c => c.Id, c => c.Name, cancellationToken);
        var tagRows = await (from link in db.VersionTags.AsNoTracking()
            join tag in db.Tags.AsNoTracking() on link.TagId equals tag.Id
            where versionIds.Contains(link.VersionId)
            orderby tag.NormalizedName
            select new { link.VersionId, tag.Name }).ToListAsync(cancellationToken);
        var tags = tagRows.ToLookup(row => row.VersionId, row => row.Name);

        var items = rows.Select(row => new DocumentSummary(row.Id, row.Number, row.Title,
            row.Author, row.CategoryId is { } id ? categories.GetValueOrDefault(id) : null,
            tags[row.VersionId].ToArray(), row.UpdatedAt)).ToArray();

        return new PageResult<DocumentSummary>(items, total, filter.Page, filter.PageSize);
    }

    public async Task<IReadOnlyList<DocumentVersionSummary>> GetVersionsAsync(Guid id, CancellationToken cancellationToken)
    {
        var document = await db.Documents.AsNoTracking().SingleOrDefaultAsync(d => d.Id == id, cancellationToken)
            ?? throw new DocumentNotFoundException(id);

        return await db.Versions.AsNoTracking().Where(v => v.DocumentId == id)
            .OrderBy(v => v.Number)
            .Select(v => new DocumentVersionSummary(v.Id, v.Number, v.Id == document.CurrentVersionId, v.CreatedAt))
            .ToListAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<string>> GetCategoriesAsync(CancellationToken cancellationToken) =>
        await db.Categories.AsNoTracking().OrderBy(c => c.NormalizedName).Select(c => c.Name)
            .ToListAsync(cancellationToken);

    public async Task<IReadOnlyList<string>> GetTagsAsync(CancellationToken cancellationToken) =>
        await db.Tags.AsNoTracking().OrderBy(t => t.NormalizedName).Select(t => t.Name)
            .ToListAsync(cancellationToken);

    private async Task<Document> FindAsync(Guid id, CancellationToken cancellationToken) =>
        await db.Documents.SingleOrDefaultAsync(d => d.Id == id, cancellationToken)
        ?? throw new DocumentNotFoundException(id);

    private async Task<CorpusState> LockCorpusAsync(CancellationToken cancellationToken)
    {
        // одна блокировка сериализует изменения текущих версий и ревизии корпуса
        var rows = await db.CorpusStates.FromSqlRaw("SELECT * FROM corpus_state WHERE \"Id\" = 1 FOR UPDATE")
            .ToListAsync(cancellationToken);

        return rows.Single();
    }

    private async Task<DocumentVersion> AddVersionAsync(Document document, NormalizedDocument input,
        CancellationToken cancellationToken)
    {
        var categoryId = await GetCategoryAsync(input.Category, cancellationToken);
        var tagIds = new List<Guid>();

        foreach (var tag in input.Tags)
        {
            var key = DocumentNormalizer.NormalizeKey(tag);
            var entity = await db.Tags.SingleOrDefaultAsync(t => t.NormalizedName == key, cancellationToken);
            if (entity is null)
            {
                entity = new Tag(Guid.NewGuid(), tag, key);
                db.Tags.Add(entity);
            }

            tagIds.Add(entity.Id);
        }

        var now = clock.GetUtcNow();
        var version = new DocumentVersion(Guid.NewGuid(), document.Id, document.CurrentVersionNumber + 1,
            input.Title, input.Author, categoryId, input.Markdown, input.PlainText,
            now < document.UpdatedAt ? document.UpdatedAt : now, tagIds);
        db.Versions.Add(version);
        indexer.Add(version);
        await db.SaveChangesAsync(cancellationToken);
        return version;
    }

    private async Task<Guid?> GetCategoryAsync(string? name, CancellationToken cancellationToken)
    {
        if (name is null)
            return null;

        var key = DocumentNormalizer.NormalizeKey(name);
        var category = await db.Categories.SingleOrDefaultAsync(c => c.NormalizedName == key, cancellationToken);
        if (category is null)
        {
            category = new Category(Guid.NewGuid(), name, key);
            db.Categories.Add(category);
        }

        return category.Id;
    }

    private async Task<DocumentDetails> DetailsAsync(Document document, DocumentVersion version,
        CancellationToken cancellationToken)
    {
        var category = version.CategoryId is { } categoryId
            ? await db.Categories.AsNoTracking().Where(c => c.Id == categoryId).Select(c => c.Name)
                .SingleAsync(cancellationToken)
            : null;

        var tags = await (from link in db.VersionTags.AsNoTracking()
            join tag in db.Tags.AsNoTracking() on link.TagId equals tag.Id
            where link.VersionId == version.Id
            orderby tag.NormalizedName
            select tag.Name).ToArrayAsync(cancellationToken);

        return new DocumentDetails(document.Id, version.Id, version.Number, document.CurrentVersionId == version.Id,
            version.Title, version.Author, category, tags, version.Markdown, version.PlainText,
            document.CreatedAt, document.UpdatedAt, version.CreatedAt);
    }
}
