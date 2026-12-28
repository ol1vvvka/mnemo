using Microsoft.EntityFrameworkCore;
using Mnemo.Api.Errors;
using Mnemo.Application.Documents;
using Mnemo.Application.Search;
using Mnemo.Infrastructure.Documents;
using Mnemo.Infrastructure.Persistence;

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
builder.Services.AddDbContext<MnemoDbContext>(options =>
    options.UseNpgsql(builder.Configuration.GetConnectionString("MnemoDb")
        ?? throw new InvalidOperationException("Строка подключения MnemoDb не задана.")));

var app = builder.Build();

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
