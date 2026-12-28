using System.Net;
using System.Net.Http.Json;
using System.Text;
using Mnemo.Application.Documents;
using Mnemo.IntegrationTests.Fixtures;

namespace Mnemo.IntegrationTests.Documents;

public sealed class DocumentsApiTests(PostgreSqlFixture fixture) : IClassFixture<PostgreSqlFixture>
{
    [Fact]
    public async Task Import_Update_List_History_Delete_Roundtrip()
    {
        using var client = fixture.CreateClient();

        var before = await client.GetFromJsonAsync<PageResult<DocumentSummary>>("/api/documents");
        Assert.NotNull(before);
        using var rejected = await ImportAsync(client, "---\ntitle: unclosed", "invalid.md");
        Assert.Equal(HttpStatusCode.BadRequest, rejected.StatusCode);
        var after = await client.GetFromJsonAsync<PageResult<DocumentSummary>>("/api/documents");
        Assert.Equal(before.Total, after!.Total);

        const string firstMarkdown = """
            ---
            title: Транзакции SQLite
            category: Базы данных
            tags: [SQL, SQLite]
            ---
            # Транзакции
            Первая редакция.
            """;
        using var response = await ImportAsync(client, firstMarkdown, "sqlite.md");
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var first = await response.Content.ReadFromJsonAsync<DocumentDetails>();
        Assert.NotNull(first);
        Assert.Equal(1, first.Version);
        Assert.Equal("Транзакции SQLite", first.Title);
        Assert.Equal("Базы данных", first.Category);
        Assert.Contains("SQLite", first.Tags);

        var filter = "/api/documents?category=" + Uri.EscapeDataString("БАЗЫ ДАННЫХ") + "&tag=sqlite&pageSize=10";
        var list = await client.GetFromJsonAsync<PageResult<DocumentSummary>>(filter);
        Assert.Contains(list!.Items, item => item.Id == first.Id);

        var update = new { markdown = "# SQLite\nВторая редакция.", expectedVersion = 1, category = "Базы данных", tags = new[] { "SQLite" } };
        using var changed = await client.PutAsJsonAsync($"/api/documents/{first.Id}", update);
        Assert.Equal(HttpStatusCode.OK, changed.StatusCode);
        var second = await changed.Content.ReadFromJsonAsync<DocumentDetails>();
        Assert.Equal(2, second!.Version);
        Assert.NotEqual(first.VersionId, second.VersionId);

        using var conflict = await client.PutAsJsonAsync($"/api/documents/{first.Id}", update);
        Assert.Equal(HttpStatusCode.Conflict, conflict.StatusCode);

        var history = await client.GetFromJsonAsync<DocumentVersionSummary[]>($"/api/documents/{first.Id}/versions");
        Assert.NotNull(history);
        Assert.Equal(new[] { 1, 2 }, history.Select(v => v.Number));
        Assert.False(history[0].IsCurrent);
        Assert.True(history[1].IsCurrent);

        var old = await client.GetFromJsonAsync<DocumentDetails>($"/api/documents/{first.Id}/versions/1");
        Assert.NotNull(old);
        Assert.Equal(firstMarkdown, old.Markdown);
        Assert.False(old.IsCurrent);
        var current = await client.GetFromJsonAsync<DocumentDetails>($"/api/documents/{first.Id}");
        Assert.Contains("Вторая редакция", current!.Markdown);

        var tags = await client.GetFromJsonAsync<string[]>("/api/tags");
        Assert.Contains("SQLite", tags!);

        using var deleted = await client.DeleteAsync($"/api/documents/{first.Id}");
        Assert.Equal(HttpStatusCode.NoContent, deleted.StatusCode);
        using var missing = await client.GetAsync($"/api/documents/{first.Id}");
        Assert.Equal(HttpStatusCode.NotFound, missing.StatusCode);
        using var deletedHistory = await client.GetAsync($"/api/documents/{first.Id}/versions/1");
        Assert.Equal(HttpStatusCode.NotFound, deletedHistory.StatusCode);
    }

    [Fact]
    public async Task Import_RejectsWrongExtensionAndMalformedUtf8()
    {
        using var client = fixture.CreateClient();

        using var invalidExtension = await ImportAsync(client, "# valid", "sample.exe");
        Assert.Equal(HttpStatusCode.BadRequest, invalidExtension.StatusCode);

        using var form = new MultipartFormDataContent();
        using var file = new ByteArrayContent([0xC3, 0x28]);
        form.Add(file, "file", "bad.md");

        using var invalidUtf8 = await client.PostAsync("/api/documents", form);
        Assert.Equal(HttpStatusCode.BadRequest, invalidUtf8.StatusCode);
    }

    private static async Task<HttpResponseMessage> ImportAsync(HttpClient client, string markdown, string name)
    {
        using var form = new MultipartFormDataContent();
        using var file = new ByteArrayContent(Encoding.UTF8.GetBytes(markdown));
        form.Add(file, "file", name);
        return await client.PostAsync("/api/documents", form);
    }
}
