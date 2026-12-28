using Mnemo.Domain.Documents;

namespace Mnemo.UnitTests.Documents;

public sealed class DocumentTests
{
    private static readonly DateTimeOffset FixedTime = new(2026, 12, 28, 8, 0, 0, TimeSpan.Zero);

    [Fact]
    public void NewDocument_RequiresNonEmptyId()
    {
        Assert.Throws<ArgumentException>(() => new Document(Guid.Empty, FixedTime));
    }

    [Fact]
    public void Advance_TracksCurrentVersionWithoutChangingOldContent()
    {
        var document = new Document(Guid.NewGuid(), FixedTime);
        var first = Version(document.Id, 1, FixedTime, "Первая редакция");
        document.Advance(first);
        var second = Version(document.Id, 2, FixedTime.AddMinutes(1), "Вторая редакция");
        document.Advance(second);

        Assert.Equal(second.Id, document.CurrentVersionId);
        Assert.Equal(2, document.CurrentVersionNumber);
        Assert.Equal(FixedTime.AddMinutes(1), document.UpdatedAt);
        Assert.Equal("Первая редакция", first.Markdown);
    }

    [Fact]
    public void Advance_RejectsVersionOfAnotherDocument()
    {
        var document = new Document(Guid.NewGuid(), FixedTime);
        var version = Version(Guid.NewGuid(), 1, FixedTime);

        Assert.Throws<ArgumentException>(() => document.Advance(version));
        Assert.Null(document.CurrentVersionId);
    }

    [Fact]
    public void Advance_RejectsSkippedOrRepeatedVersion()
    {
        var document = new Document(Guid.NewGuid(), FixedTime);

        Assert.Throws<InvalidOperationException>(() => document.Advance(Version(document.Id, 2, FixedTime)));
        document.Advance(Version(document.Id, 1, FixedTime));
        Assert.Throws<InvalidOperationException>(() => document.Advance(Version(document.Id, 1, FixedTime)));

        Assert.Equal(1, document.CurrentVersionNumber);
    }

    [Fact]
    public void Advance_RejectsEarlierTimestamp()
    {
        var document = new Document(Guid.NewGuid(), FixedTime);

        Assert.Throws<InvalidOperationException>(() =>
            document.Advance(Version(document.Id, 1, FixedTime.AddSeconds(-1))));
    }

    [Fact]
    public void Version_DeduplicatesTagsAndPreservesOriginalMarkdown()
    {
        var id = Guid.NewGuid();
        var tag = Guid.NewGuid();
        var version = new DocumentVersion(id, Guid.NewGuid(), 1, "SQLite", null, null,
            "# SQLite", "SQLite", FixedTime, [tag, tag]);

        var link = Assert.Single(version.Tags);
        Assert.Equal(id, link.VersionId);
        Assert.Equal(tag, link.TagId);
        Assert.Equal("# SQLite", version.Markdown);
    }

    [Fact]
    public void Version_RequiresPositiveNumberAndNonemptyContent()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => Version(Guid.NewGuid(), 0, FixedTime));
        Assert.Throws<ArgumentException>(() => Version(Guid.NewGuid(), 1, FixedTime, "  "));
    }

    private static DocumentVersion Version(Guid documentId, int number, DateTimeOffset at, string markdown = "Черновик") =>
        new(Guid.NewGuid(), documentId, number, "Заголовок", null, null, markdown, markdown, at);
}
