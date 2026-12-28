using System.Net;
using System.Net.Http.Json;
using System.Text;
using Mnemo.Application.Documents;
using Mnemo.Application.Search;
using Mnemo.IntegrationTests.Fixtures;

namespace Mnemo.IntegrationTests.Search;

public sealed class SearchApiTests(PostgreSqlFixture fixture) : IClassFixture<PostgreSqlFixture>
{
    [Fact]
    public async Task Search_RanksCurrentVersions_AndRebuildPreservesResults()
    {
        using var client = fixture.CreateClient();

        var focused = await ImportAsync(client, """
            ---
            title: Транзакции SQLite
            category: Данные
            tags: [sqlite, база]
            ---
            SQLite транзакции. Транзакции SQLite обеспечивают атомарность.
            """);
        var incidental = await ImportAsync(client, "# Общий конспект\n" +
            string.Join(' ', Enumerable.Repeat("Программы операционные системы алгоритмы протоколы.", 20)) +
            "\nТранзакции SQLite.");
        var unrelated = await ImportAsync(client, "# Сети\nEthernet и адресация.");
        var q = Uri.EscapeDataString("транзакции SQLite");

        var page = await client.GetFromJsonAsync<SearchPage>($"/api/search?q={q}");
        Assert.NotNull(page);
        Assert.Equal(2, page.Total);
        Assert.Equal(focused.Id, page.Items[0].DocumentId);
        Assert.Equal(incidental.Id, page.Items[1].DocumentId);
        Assert.True(page.Items[0].Score > page.Items[1].Score);
        Assert.DoesNotContain(page.Items, item => item.DocumentId == unrelated.Id);
        Assert.All(page.Items[0].Matches, match =>
            Assert.InRange(match.Start + match.Length, 1, page.Items[0].Snippet.Length));

        var filtered = await client.GetFromJsonAsync<SearchPage>($"/api/search?q={q}&category=" +
            Uri.EscapeDataString("данные") + "&tag=sqlite");
        Assert.Equal(focused.Id, Assert.Single(filtered!.Items).DocumentId);

        var secondPage = await client.GetFromJsonAsync<SearchPage>($"/api/search?q={q}&page=2&pageSize=1");
        Assert.Equal(2, secondPage!.Total);
        Assert.Equal(incidental.Id, Assert.Single(secondPage.Items).DocumentId);

        using var updated = await client.PutAsJsonAsync($"/api/documents/{focused.Id}",
            new { markdown = "# Совсем другой текст\nГрафические редакторы.", expectedVersion = 1 });
        Assert.Equal(HttpStatusCode.OK, updated.StatusCode);

        var after = await client.GetFromJsonAsync<SearchPage>($"/api/search?q={q}");
        Assert.NotNull(after);
        Assert.Equal(incidental.Id, Assert.Single(after.Items).DocumentId);
        Assert.True(after.Revision > page.Revision);

        using var rebuild = await client.PostAsync("/api/search/reindex", null);
        Assert.Equal(HttpStatusCode.NoContent, rebuild.StatusCode);
        var rebuilt = await client.GetFromJsonAsync<SearchPage>($"/api/search?q={q}");
        Assert.Equal(incidental.Id, Assert.Single(rebuilt!.Items).DocumentId);
        Assert.Equal(after.Items[0].Score, rebuilt.Items[0].Score, precision: 12);
        Assert.True(rebuilt.Revision > after.Revision);

        using var delete = await client.DeleteAsync($"/api/documents/{incidental.Id}");
        Assert.Equal(HttpStatusCode.NoContent, delete.StatusCode);
        var empty = await client.GetFromJsonAsync<SearchPage>($"/api/search?q={q}");
        Assert.Empty(empty!.Items);
    }

    [Fact]
    public async Task Search_RejectsInvalidQueryAndSort()
    {
        using var client = fixture.CreateClient();

        using var empty = await client.GetAsync("/api/search?q=+++%21");
        Assert.Equal(HttpStatusCode.BadRequest, empty.StatusCode);
        using var invalidSort = await client.GetAsync("/api/search?q=sql&sort=wrong");
        Assert.Equal(HttpStatusCode.BadRequest, invalidSort.StatusCode);
    }

    [Fact]
    public async Task Cache_RepeatedQueryHitsRedis_AndUpdateInvalidates()
    {
        using var client = fixture.CreateClient();

        var document = await ImportAsync(client, "# Кэширование\ncacheproof cacheproof");
        const string url = "/api/search?q=cacheproof";

        var first = await client.GetFromJsonAsync<SearchPage>(url);
        Assert.NotNull(first);
        Assert.False(first.CacheHit);
        Assert.Equal(document.Id, Assert.Single(first.Items).DocumentId);

        var second = await client.GetFromJsonAsync<SearchPage>(url);
        Assert.NotNull(second);
        Assert.True(second.CacheHit);
        Assert.Equal(first.Revision, second.Revision);
        Assert.Equal(first.Items[0].Score, second.Items[0].Score);

        var filtered = await client.GetFromJsonAsync<SearchPage>(url + "&category=absent");
        Assert.NotNull(filtered);
        Assert.False(filtered.CacheHit);
        Assert.Empty(filtered.Items);

        using var updated = await client.PutAsJsonAsync($"/api/documents/{document.Id}",
            new { markdown = "# New cacheproof\nНовое содержимое.", expectedVersion = 1 });
        Assert.Equal(HttpStatusCode.OK, updated.StatusCode);

        var third = await client.GetFromJsonAsync<SearchPage>(url);
        Assert.NotNull(third);
        Assert.False(third.CacheHit);
        Assert.True(third.Revision > second.Revision);
        Assert.Equal(2, Assert.Single(third.Items).Version);

        var fourth = await client.GetFromJsonAsync<SearchPage>(url);
        Assert.True(fourth!.CacheHit);
        using var deleted = await client.DeleteAsync($"/api/documents/{document.Id}");
        Assert.Equal(HttpStatusCode.NoContent, deleted.StatusCode);
    }
    private static async Task<DocumentDetails> ImportAsync(HttpClient client, string markdown)
    {
        using var form = new MultipartFormDataContent();
        using var file = new ByteArrayContent(Encoding.UTF8.GetBytes(markdown));
        form.Add(file, "file", "synthetic.md");

        using var response = await client.PostAsync("/api/documents", form);
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<DocumentDetails>())!;
    }
}
