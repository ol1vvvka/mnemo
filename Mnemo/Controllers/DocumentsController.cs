using System.ComponentModel.DataAnnotations;
using System.Text;
using Microsoft.AspNetCore.Mvc;
using Mnemo.Application.Documents;

namespace Mnemo.Api.Controllers;

[ApiController]
[Route("api/documents")]
public sealed class DocumentsController(DocumentService service) : ControllerBase
{
    [HttpPost]
    [Consumes("multipart/form-data")]
    [RequestSizeLimit(DocumentNormalizer.MaxMarkdownBytes + 65_536)]
    [ProducesResponseType<DocumentDetails>(StatusCodes.Status201Created)]
    public async Task<ActionResult<DocumentDetails>> Import([FromForm] ImportDocumentForm form,
        CancellationToken cancellationToken)
    {
        if (form.File.Length > DocumentNormalizer.MaxMarkdownBytes)
            throw new DocumentTooLargeException("Файл превышает допустимый размер.");

        string markdown;
        try
        {
            using var stream = form.File.OpenReadStream();
            using var reader = new StreamReader(stream, new UTF8Encoding(false, true),
                detectEncodingFromByteOrderMarks: false);
            markdown = await reader.ReadToEndAsync(cancellationToken);
        }
        catch (DecoderFallbackException)
        {
            throw new DocumentValidationException("Файл должен иметь кодировку UTF-8.");
        }

        var result = await service.CreateAsync(new DocumentInput(markdown, form.File.FileName, form.Title,
            form.Author, form.Category, form.Tags), cancellationToken);

        return CreatedAtAction(nameof(Get), new { id = result.Id }, result);
    }

    [HttpGet]
    public Task<PageResult<DocumentSummary>> List([FromQuery] string? category, [FromQuery] string? tag,
        [FromQuery] string? author, CancellationToken cancellationToken, [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20) =>
        service.ListAsync(new DocumentFilter(category, tag, author, page, pageSize), cancellationToken);

    [HttpGet("{id:guid}")]
    public Task<DocumentDetails> Get(Guid id, CancellationToken cancellationToken) =>
        service.GetAsync(id, null, cancellationToken);

    [HttpPut("{id:guid}")]
    [RequestSizeLimit(7_340_032)]
    public Task<DocumentDetails> Update(Guid id, UpdateDocumentRequest request, CancellationToken cancellationToken) =>
        service.UpdateAsync(id, request.ExpectedVersion, new DocumentInput(request.Markdown, Title: request.Title,
            Author: request.Author, Category: request.Category, Tags: request.Tags), cancellationToken);

    [HttpDelete("{id:guid}")]
    public async Task<IActionResult> Delete(Guid id, CancellationToken cancellationToken)
    {
        await service.DeleteAsync(id, cancellationToken);
        return NoContent();
    }

    [HttpGet("{id:guid}/versions")]
    public Task<IReadOnlyList<DocumentVersionSummary>> Versions(Guid id, CancellationToken cancellationToken) =>
        service.GetVersionsAsync(id, cancellationToken);

    [HttpGet("{id:guid}/versions/{version:int}")]
    public Task<DocumentDetails> GetVersion(Guid id, int version, CancellationToken cancellationToken) =>
        service.GetAsync(id, version, cancellationToken);
}

public sealed record ImportDocumentForm
{
    [Required]
    public required IFormFile File { get; init; }
    public string? Title { get; init; }
    public string? Author { get; init; }
    public string? Category { get; init; }
    public string[]? Tags { get; init; }
}

public sealed record UpdateDocumentRequest
{
    [Required]
    public required string Markdown { get; init; }
    [Range(1, int.MaxValue)]
    public int ExpectedVersion { get; init; }
    public string? Title { get; init; }
    public string? Author { get; init; }
    public string? Category { get; init; }
    public string[]? Tags { get; init; }
}
