using Microsoft.AspNetCore.Mvc;
using Mnemo.Application.Documents;

namespace Mnemo.Api.Controllers;

[ApiController]
[Route("api")]
public sealed class MetadataController(DocumentService service) : ControllerBase
{
    [HttpGet("categories")]
    public Task<IReadOnlyList<string>> GetCategories(CancellationToken cancellationToken) =>
        service.GetCategoriesAsync(cancellationToken);

    [HttpGet("tags")]
    public Task<IReadOnlyList<string>> GetTags(CancellationToken cancellationToken) =>
        service.GetTagsAsync(cancellationToken);
}
