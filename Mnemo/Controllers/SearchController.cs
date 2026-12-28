using Microsoft.AspNetCore.Mvc;
using Mnemo.Application.Search;

namespace Mnemo.Api.Controllers;

[ApiController]
[Route("api/search")]
public sealed class SearchController(SearchService service, ISearchStore store) : ControllerBase
{
    [HttpGet]
    public Task<SearchPage> Search([FromQuery] string q, [FromQuery] string? category, [FromQuery] string? tag,
        [FromQuery] string? author, [FromQuery] DateTimeOffset? from, [FromQuery] DateTimeOffset? to,
        CancellationToken cancellationToken, [FromQuery] string sort = "relevance", [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20) =>
        service.SearchAsync(new SearchRequest(q, category, tag, author, from, to, sort, page, pageSize), cancellationToken);

    [HttpPost("reindex")]
    public async Task<IActionResult> Reindex(CancellationToken cancellationToken)
    {
        await store.RebuildAsync(true, cancellationToken);
        return NoContent();
    }
}
