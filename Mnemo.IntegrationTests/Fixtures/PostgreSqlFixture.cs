using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Mnemo.Infrastructure.Persistence;
using Testcontainers.PostgreSql;
using Testcontainers.Redis;

namespace Mnemo.IntegrationTests.Fixtures;

public sealed class PostgreSqlFixture : IAsyncLifetime
{
    private readonly PostgreSqlContainer _container = new PostgreSqlBuilder("postgres:18.7")
        .WithDatabase("mnemo_tests")
        .WithUsername("mnemo_test")
        .WithPassword(Guid.NewGuid().ToString("N"))
        .Build();

    private readonly RedisContainer _redis = new RedisBuilder("redis:8.4.10-alpine").Build();
    private WebApplicationFactory<Program>? _factory;

    public HttpClient CreateClient() => (_factory ?? throw new InvalidOperationException("Стенд не запущен."))
        .CreateClient(new WebApplicationFactoryClientOptions { BaseAddress = new Uri("https://localhost") });

    public async Task InitializeAsync()
    {
        await _container.StartAsync();
        await _redis.StartAsync();

        var connectionString = _container.GetConnectionString();
        var options = new DbContextOptionsBuilder<MnemoDbContext>().UseNpgsql(connectionString).Options;
        await using var db = new MnemoDbContext(options);
        await db.Database.MigrateAsync();

        _factory = new WebApplicationFactory<Program>().WithWebHostBuilder(builder =>
            builder.ConfigureAppConfiguration((_, configuration) => configuration.AddInMemoryCollection(
                new Dictionary<string, string?>
                {
                    ["ConnectionStrings:MnemoDb"] = connectionString,
                    ["ConnectionStrings:Redis"] = _redis.GetConnectionString()
                })));
    }

    public async Task DisposeAsync()
    {
        if (_factory is not null)
            await _factory.DisposeAsync();

        await _redis.DisposeAsync();
        await _container.DisposeAsync();
    }
}
