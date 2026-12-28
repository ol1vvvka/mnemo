namespace Mnemo.Domain.Documents;

public sealed class Document
{
    private Document() { }

    public Document(Guid id, DateTimeOffset createdAt)
    {
        if (id == Guid.Empty)
            throw new ArgumentException("Идентификатор документа не задан.", nameof(id));

        Id = id;
        CreatedAt = createdAt.ToUniversalTime();
        UpdatedAt = CreatedAt;
    }

    public Guid Id { get; private set; }
    public Guid? CurrentVersionId { get; private set; }
    public int CurrentVersionNumber { get; private set; }
    public DateTimeOffset CreatedAt { get; private set; }
    public DateTimeOffset UpdatedAt { get; private set; }

    public void Advance(DocumentVersion version)
    {
        ArgumentNullException.ThrowIfNull(version);

        if (version.DocumentId != Id)
            throw new ArgumentException("Версия принадлежит другому документу.", nameof(version));

        if (version.Number != checked(CurrentVersionNumber + 1))
            throw new InvalidOperationException("Номер версии должен быть следующим.");

        if (version.CreatedAt < UpdatedAt)
            throw new InvalidOperationException("Время версии не может быть раньше предыдущей.");

        CurrentVersionId = version.Id;
        CurrentVersionNumber = version.Number;
        UpdatedAt = version.CreatedAt;
    }
}
