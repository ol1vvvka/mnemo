using Mnemo.Application.Search;

namespace Mnemo.UnitTests.Search;

public sealed class SearchTokenizerTests
{
    private readonly SearchTokenizer _tokenizer = new();

    [Fact]
    public void Tokenize_NormalizesMixedLanguagesAndPreservesPositions()
    {
        const string text = "SQLite, ТРАНЗАКЦИИ SQLite 42";
        var tokens = _tokenizer.Tokenize(text).ToArray();

        Assert.Equal(new[] { "sqlite", "транзакции", "sqlite", "42" }, tokens.Select(t => t.Term));
        Assert.Equal("ТРАНЗАКЦИИ", text.Substring(tokens[1].Start, tokens[1].Length));
    }

    [Fact]
    public void Analyze_ComputesTermFrequencyAndDocumentLength()
    {
        var result = _tokenizer.Analyze("База база SQL.");

        Assert.Equal(3, result.Length);
        Assert.Equal(2, result.Frequencies["база"]);
        Assert.Equal(1, result.Frequencies["sql"]);
    }

    [Fact]
    public void Tokenize_IgnoresOversizeTermAndNormalizesCompatibilityForms()
    {
        var result = _tokenizer.Tokenize("ＳＱＬ " + new string('a', 65)).ToArray();

        Assert.Equal("sql", Assert.Single(result).Term);
    }
}
