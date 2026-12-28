using Microsoft.EntityFrameworkCore;
using Mnemo.Api.Errors;
using Mnemo.Application.Documents;
using Mnemo.Application.Search;
using Mnemo.Infrastructure.Documents;
using Mnemo.Infrastructure.Persistence;
using Mnemo.Infrastructure.Search;
using StackExchange.Redis;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddControllers();
builder.Services.AddOpenApi();
builder.Services.AddHealthChecks();
builder.Services.AddProblemDetails();
builder.Services.AddExceptionHandler<DocumentExceptionHandler>();
builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddSingleton<IDocumentParser, MarkdownParser>();
builder.Services.AddScoped<DocumentNormalizer>();
builder.Services.AddScoped<IDocumentStore, DocumentStore>();
builder.Services.AddScoped<DocumentService>();
builder.Services.AddSingleton<SearchTokenizer>();
builder.Services.AddSingleton<IRelevanceScorer, Bm25Scorer>();
builder.Services.AddSingleton<SnippetBuilder>();
builder.Services.AddScoped<SearchIndexer>();
builder.Services.AddScoped<ISearchStore, SearchStore>();
builder.Services.AddScoped<SearchService>();

builder.Services.AddStackExchangeRedisCache(_ => { });
builder.Services.AddOptions<Microsoft.Extensions.Caching.StackExchangeRedis.RedisCacheOptions>()
    .Configure<IConfiguration>((options, config) =>
    {
        var connectionString = config.GetConnectionString("Redis");
        if (string.IsNullOrWhiteSpace(connectionString))
            return;

        var configuration = ConfigurationOptions.Parse(connectionString);
        configuration.AbortOnConnectFail = false;
        configuration.ConnectTimeout = 1000;
        configuration.SyncTimeout = 1000;
        configuration.AsyncTimeout = 1000;
        configuration.ConnectRetry = 0;
        options.ConfigurationOptions = configuration;
    });
builder.Services.AddSingleton<ISearchCache>(services =>
    string.IsNullOrWhiteSpace(services.GetRequiredService<IConfiguration>().GetConnectionString("Redis"))
        ? new NoSearchCache()
        : ActivatorUtilities.CreateInstance<RedisSearchCache>(services));
builder.Services.AddDbContext<MnemoDbContext>(options =>
    options.UseNpgsql(builder.Configuration.GetConnectionString("MnemoDb")
        ?? throw new InvalidOperationException("Строка подключения MnemoDb не задана.")));

var app = builder.Build();

if (!app.Environment.IsDevelopment())
    throw new InvalidOperationException("MVP без аутентификации предназначен только для локального Development-стенда.");

if (app.Configuration.GetValue<bool>("Mnemo:ApplyMigrations"))
{
    if (!app.Environment.IsDevelopment())
        throw new InvalidOperationException("Автоматические миграции разрешены только на локальном стенде.");

    await using var scope = app.Services.CreateAsyncScope();
    await scope.ServiceProvider.GetRequiredService<MnemoDbContext>().Database.MigrateAsync();
}

app.UseExceptionHandler();
if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
}

if (!app.Environment.IsDevelopment() || app.Configuration.GetValue("Mnemo:HttpsRedirection", true))
{
    app.UseHttpsRedirection();
}

app.UseAuthorization();

app.MapHealthChecks("/health");
app.MapControllers();

app.Run();

public partial class Program { }
