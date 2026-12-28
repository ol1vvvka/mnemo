using Mnemo.Application.Search;

namespace Mnemo.UnitTests.Search;

public sealed class Bm25ScorerTests
{
    private readonly Bm25Scorer _scorer = new();

    [Fact]
    public void Score_MatchesReferenceCalculation()
    {
        var document = new TokenizedText(4, new Dictionary<string, int> { ["sql"] = 2 });
        var corpus = new CorpusStatistics(2, 6, new Dictionary<string, int> { ["sql"] = 1 });

        var score = _scorer.Score(["sql"], document, corpus);

        Assert.Equal(1.0516715842978481, score, precision: 12);
    }

    [Fact]
    public void Score_PrefersFocusedDocumentOverLongIncidentalMention()
    {
        var focused = new TokenizedText(8, new Dictionary<string, int> { ["sqlite"] = 2, ["транзакции"] = 2 });
        var incidental = new TokenizedText(60, new Dictionary<string, int> { ["sqlite"] = 1, ["транзакции"] = 1 });
        var corpus = new CorpusStatistics(3, 25, new Dictionary<string, int> { ["sqlite"] = 2, ["транзакции"] = 2 });

        Assert.True(_scorer.Score(["sqlite", "транзакции"], focused, corpus)
            > _scorer.Score(["sqlite", "транзакции"], incidental, corpus));
    }

    [Fact]
    public void Score_UsesFullCorpusStatisticsNotOnlyCandidates()
    {
        var document = new TokenizedText(4, new Dictionary<string, int> { ["sql"] = 2 });
        var rare = new CorpusStatistics(100, 4, new Dictionary<string, int> { ["sql"] = 1 });
        var common = new CorpusStatistics(100, 4, new Dictionary<string, int> { ["sql"] = 90 });

        Assert.True(_scorer.Score(["sql"], document, rare) > _scorer.Score(["sql"], document, common));
    }

    [Fact]
    public void Score_HandlesEmptyCorpusAndAbsentTerms()
    {
        var doc = new TokenizedText(2, new Dictionary<string, int> { ["sql"] = 1 });

        Assert.Equal(0, _scorer.Score(["sql"], doc, new CorpusStatistics(0, 0, new Dictionary<string, int>())));
        Assert.Equal(0, _scorer.Score(["other"], doc, new CorpusStatistics(1, 2, new Dictionary<string, int> { ["sql"] = 1 })));
    }

    [Fact]
    public void Score_DoesNotMultiplyDuplicateQueryTerms()
    {
        var doc = new TokenizedText(2, new Dictionary<string, int> { ["sql"] = 1 });
        var corpus = new CorpusStatistics(1, 2, new Dictionary<string, int> { ["sql"] = 1 });

        Assert.Equal(_scorer.Score(["sql"], doc, corpus), _scorer.Score(["sql", "sql"], doc, corpus));
    }
}
