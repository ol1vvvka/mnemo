using Mnemo.Application.Search;

namespace Mnemo.UnitTests.Search;

public sealed class SnippetBuilderTests
{
    private readonly SnippetBuilder _builder = new(new SearchTokenizer());

    [Fact]
    public void Build_PreservesPlainTextAndOffsets()
    {
        const string text = "Сервис использует SQLite. <script>alert('x')</script>";
        var result = _builder.Build(text, "Заголовок", ["sqlite"]);

        Assert.Equal(text, result.Text);
        var match = Assert.Single(result.Matches);
        Assert.Equal("SQLite", result.Text.Substring(match.Start, match.Length));
    }

    [Fact]
    public void Build_FallsBackToTitleForTitleOnlyMatch()
    {
        var result = _builder.Build("Описание без термина", "SQLite", ["sqlite"]);
        Assert.Equal("SQLite", result.Text);
        Assert.Equal(new TextMatch(0, 6), Assert.Single(result.Matches));
    }
}
