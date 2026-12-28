using Mnemo.Application.Search;
using Mnemo.Domain.Documents;

namespace Mnemo.Infrastructure.Persistence;

public sealed class SearchIndexer(MnemoDbContext db, SearchTokenizer tokenizer)
{
    public const int CurrentIndexVersion = 1;

    public void Add(DocumentVersion version)
    {
        var analyzed = tokenizer.Analyze(version.Title + "\n" + version.PlainText);
        var lexemes = analyzed.Frequencies.Keys.Order(StringComparer.Ordinal).ToArray();

        db.SearchIndexes.Add(new SearchDocumentIndex(version.Id, analyzed.Length, lexemes));
        db.SearchTerms.AddRange(analyzed.Frequencies.Select(pair => new SearchTerm(version.Id, pair.Key, pair.Value)));
    }
}
