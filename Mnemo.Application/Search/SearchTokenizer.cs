using System.Text;
using System.Text.RegularExpressions;

namespace Mnemo.Application.Search;

public sealed record TextToken(string Term, int Start, int Length);

public sealed record TokenizedText(int Length, IReadOnlyDictionary<string, int> Frequencies);

public sealed partial class SearchTokenizer
{
    private const int MaxTermLength = 64;

    [GeneratedRegex(@"[\p{L}\p{M}\p{Nd}]+", RegexOptions.CultureInvariant | RegexOptions.NonBacktracking)]
    private static partial Regex Words();

    public IEnumerable<TextToken> Tokenize(string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        foreach (Match match in Words().Matches(text))
        {
            var term = match.Value.Normalize(NormalizationForm.FormKC).ToLowerInvariant();
            if (term.Length is > 0 and <= MaxTermLength && Words().Match(term) is { Success: true } normalized
                && normalized.Length == term.Length)
                yield return new TextToken(term, match.Index, match.Length);
        }
    }

    public TokenizedText Analyze(string text)
    {
        var frequencies = new Dictionary<string, int>(StringComparer.Ordinal);
        var length = 0;
        foreach (var token in Tokenize(text))
        {
            frequencies[token.Term] = frequencies.GetValueOrDefault(token.Term) + 1;
            length++;
        }

        return new TokenizedText(length, frequencies);
    }
}
