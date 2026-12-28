namespace Mnemo.Application.Documents;

public sealed class DocumentService(DocumentNormalizer normalizer, IDocumentStore store)
{
    public Task<DocumentDetails> CreateAsync(DocumentInput input, CancellationToken cancellationToken) =>
        store.CreateAsync(normalizer.Normalize(input), cancellationToken);

    public Task<DocumentDetails> UpdateAsync(Guid id, int expectedVersion, DocumentInput input,
        CancellationToken cancellationToken)
    {
        if (expectedVersion < 1)
            throw new DocumentValidationException("Требуется положительный номер текущей версии.");

        return store.UpdateAsync(id, expectedVersion, normalizer.Normalize(input), cancellationToken);
    }

    public Task DeleteAsync(Guid id, CancellationToken cancellationToken) =>
        store.DeleteAsync(id, cancellationToken);

    public Task<DocumentDetails> GetAsync(Guid id, int? version, CancellationToken cancellationToken)
    {
        if (version is < 1)
            throw new DocumentValidationException("Номер версии должен быть положительным.");

        return store.GetAsync(id, version, cancellationToken);
    }

    public Task<PageResult<DocumentSummary>> ListAsync(DocumentFilter filter, CancellationToken cancellationToken)
    {
        if (filter.Page is < 1 or > 100_000 || filter.PageSize is < 1 or > 100)
            throw new DocumentValidationException("Недопустимый размер или номер страницы.");

        return store.ListAsync(filter, cancellationToken);
    }

    public Task<IReadOnlyList<DocumentVersionSummary>> GetVersionsAsync(Guid id, CancellationToken cancellationToken) =>
        store.GetVersionsAsync(id, cancellationToken);

    public Task<IReadOnlyList<string>> GetCategoriesAsync(CancellationToken cancellationToken) =>
        store.GetCategoriesAsync(cancellationToken);

    public Task<IReadOnlyList<string>> GetTagsAsync(CancellationToken cancellationToken) =>
        store.GetTagsAsync(cancellationToken);
}
