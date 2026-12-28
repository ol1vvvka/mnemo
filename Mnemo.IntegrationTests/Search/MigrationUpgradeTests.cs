using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.Extensions.Configuration;
using Mnemo.Application.Search;
using Mnemo.Infrastructure.Persistence;
using System.Net.Http.Json;
using Testcontainers.PostgreSql;

namespace Mnemo.IntegrationTests.Search;

public sealed class MigrationUpgradeTests
{
    [Fact]
    public async Task ExistingVersion_IsIndexedAfterMigrationWithoutLosingContent()
    {
        await using var container = new PostgreSqlBuilder("postgres:18.7")
            .WithDatabase("mnemo_upgrade_test")
            .WithUsername("mnemo_test")
            .WithPassword(Guid.NewGuid().ToString("N"))
            .Build();

        await container.StartAsync();
        var connectionString = container.GetConnectionString();
        var options = new DbContextOptionsBuilder<MnemoDbContext>().UseNpgsql(connectionString).Options;

        var id = Guid.NewGuid();
        var versionId = Guid.NewGuid();
        var now = new DateTimeOffset(2026, 12, 28, 8, 0, 0, TimeSpan.Zero);
        const string markdown = "# Документ\nmigrationproof";
        const string title = "Документ";
        const string text = "migrationproof";

        await using (var db = new MnemoDbContext(options))
        {
            await db.GetService<IMigrator>().MigrateAsync("InitialDocuments");
            await db.Database.ExecuteSqlInterpolatedAsync(
                $"INSERT INTO documents (\"Id\",\"CreatedAt\",\"CurrentVersionNumber\",\"UpdatedAt\") VALUES ({id},{now},0,{now})");
            await db.Database.ExecuteSqlInterpolatedAsync(
                $"INSERT INTO document_versions (\"Id\",\"DocumentId\",\"Number\",\"Title\",\"Markdown\",\"PlainText\",\"CreatedAt\") VALUES ({versionId},{id},1,{title},{markdown},{text},{now})");
            await db.Database.ExecuteSqlInterpolatedAsync(
                $"UPDATE documents SET \"CurrentVersionId\"={versionId},\"CurrentVersionNumber\"=1 WHERE \"Id\"={id}");
            await db.Database.MigrateAsync();
        }

        await using var factory = new WebApplicationFactory<Program>().WithWebHostBuilder(builder =>
            builder.ConfigureAppConfiguration((_, configuration) => configuration.AddInMemoryCollection(
                new Dictionary<string, string?> { ["ConnectionStrings:MnemoDb"] = connectionString })));

        using var client = factory.CreateClient(new WebApplicationFactoryClientOptions
        {
            BaseAddress = new Uri("https://localhost")
        });

        var result = await client.GetFromJsonAsync<SearchPage>("/api/search?q=migrationproof");
        Assert.NotNull(result);
        var hit = Assert.Single(result.Items);
        Assert.Equal(id, hit.DocumentId);
        Assert.Equal(versionId, hit.VersionId);

        await using var verify = new MnemoDbContext(options);
        var original = await verify.Versions.SingleAsync(v => v.Id == versionId);
        Assert.Equal(markdown, original.Markdown);
    }
}
