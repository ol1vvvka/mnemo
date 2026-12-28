namespace Mnemo.Application.Search;

public sealed record CorpusStatistics(int DocumentCount, double AverageDocumentLength,
    IReadOnlyDictionary<string, int> DocumentFrequencies);

public interface IRelevanceScorer
{
    string Name { get; }
    double Score(IReadOnlyCollection<string> terms, TokenizedText document, CorpusStatistics corpus);
}

public sealed class Bm25Scorer : IRelevanceScorer
{
    private readonly double _k1;
    private readonly double _b;

    public Bm25Scorer(double k1 = 1.2, double b = 0.75)
    {
        if (!double.IsFinite(k1) || k1 <= 0)
            throw new ArgumentOutOfRangeException(nameof(k1));
        if (!double.IsFinite(b) || b is < 0 or > 1)
            throw new ArgumentOutOfRangeException(nameof(b));

        _k1 = k1;
        _b = b;
    }

    public string Name => "bm25";

    public double Score(IReadOnlyCollection<string> terms, TokenizedText document, CorpusStatistics corpus)
    {
        if (corpus.DocumentCount <= 0 || !double.IsFinite(corpus.AverageDocumentLength) ||
            corpus.AverageDocumentLength <= 0 || document.Length <= 0)
            return 0;

        var score = 0d;
        foreach (var term in terms.Distinct(StringComparer.Ordinal))
        {
            var tf = document.Frequencies.GetValueOrDefault(term);
            var df = corpus.DocumentFrequencies.GetValueOrDefault(term);
            if (tf <= 0 || df <= 0 || df > corpus.DocumentCount)
                continue;

            var idf = Math.Log(1 + (corpus.DocumentCount - df + 0.5) / (df + 0.5));
            var lengthNormalization = 1 - _b + _b * document.Length / corpus.AverageDocumentLength;
            score += idf * tf * (_k1 + 1) / (tf + _k1 * lengthNormalization);
        }

        return score;
    }
}
