namespace Mnemo.Application.Search;

public sealed record HighlightedText(string Text, IReadOnlyList<TextMatch> Matches);

public sealed class SnippetBuilder(SearchTokenizer tokenizer)
{
    private const int MaxLength = 220;

    public HighlightedText Build(string body, string title, IReadOnlyCollection<string> terms)
    {
        var query = terms.ToHashSet(StringComparer.Ordinal);
        var candidates = tokenizer.Tokenize(body).Where(t => query.Contains(t.Term)).ToArray();
        var text = body;

        if (candidates.Length == 0)
        {
            text = title;
            candidates = tokenizer.Tokenize(title).Where(t => query.Contains(t.Term)).ToArray();
        }

        var start = candidates.Length == 0 ? 0 : Math.Max(0, candidates[0].Start - 50);
        var end = Math.Min(text.Length, start + MaxLength);
        if (start > 0 && char.IsLowSurrogate(text[start]))
            start--;
        if (end > 0 && end < text.Length && char.IsHighSurrogate(text[end - 1]))
            end--;

        var fragment = text[start..end];
        var matches = candidates.Where(t => t.Start >= start && t.Start + t.Length <= end)
            .Select(t => new TextMatch(t.Start - start, t.Length)).ToArray();

        return new HighlightedText(fragment, matches);
    }
}
