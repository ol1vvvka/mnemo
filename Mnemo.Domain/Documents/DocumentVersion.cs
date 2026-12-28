namespace Mnemo.Domain.Documents;

public sealed class DocumentVersion
{
    private readonly List<VersionTag> _tags = [];

    private DocumentVersion() { }

    public DocumentVersion(Guid id, Guid documentId, int number, string title, string? author,
        Guid? categoryId, string markdown, string plainText, DateTimeOffset createdAt,
        IEnumerable<Guid>? tagIds = null)
    {
        if (id == Guid.Empty || documentId == Guid.Empty)
            throw new ArgumentException("Идентификаторы документа и версии обязательны.");

        if (number < 1)
            throw new ArgumentOutOfRangeException(nameof(number));
        ArgumentException.ThrowIfNullOrWhiteSpace(title);
        ArgumentException.ThrowIfNullOrWhiteSpace(markdown);
        ArgumentNullException.ThrowIfNull(plainText);

        Id = id;
        DocumentId = documentId;
        Number = number;
        Title = title;
        Author = author;
        CategoryId = categoryId;
        Markdown = markdown;
        PlainText = plainText;
        CreatedAt = createdAt.ToUniversalTime();

        if (tagIds is not null)
        {
            foreach (var tagId in tagIds.Distinct())
                _tags.Add(new VersionTag(id, tagId));
        }
    }

    public Guid Id { get; private set; }
    public Guid DocumentId { get; private set; }
    public int Number { get; private set; }
    public string Title { get; private set; } = null!;
    public string? Author { get; private set; }
    public Guid? CategoryId { get; private set; }
    public string Markdown { get; private set; } = null!;
    public string PlainText { get; private set; } = null!;
    public DateTimeOffset CreatedAt { get; private set; }
    public IReadOnlyCollection<VersionTag> Tags => _tags;
}
