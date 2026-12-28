namespace Mnemo.Domain.Documents;

public sealed class VersionTag
{
    private VersionTag() { }

    public VersionTag(Guid versionId, Guid tagId)
    {
        if (versionId == Guid.Empty || tagId == Guid.Empty)
            throw new ArgumentException("Идентификаторы версии и тега обязательны.");

        VersionId = versionId;
        TagId = tagId;
    }

    public Guid VersionId { get; private set; }
    public Guid TagId { get; private set; }
}
