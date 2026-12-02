using Microsoft.AspNetCore.Mvc;
using POSManager.Application.DTOs.Import;
using POSManager.Application.Import;
using POSManager.Application.Services;

namespace POSManager.Api.Controllers;

/// <summary>Import products from CSV, Excel (.xlsx), Word (.docx) and text-based PDF files.</summary>
[ApiController]
[Route("api/[controller]")]
public class ImportController(ImportService service) : ControllerBase
{
    /// <summary>Reads and validates a file. Nothing is saved.</summary>
    [HttpPost("preview")]
    [RequestSizeLimit(12_000_000)]
    public async Task<IActionResult> Preview(IFormFile file)
    {
        if (file is null || file.Length == 0)
            return BadRequest(new { message = "Choose a file to import." });

        if (file.Length > TableReader.MaxFileBytes)
            return BadRequest(new { message = "The file is larger than 10 MB." });

        try
        {
            using var buffer = new MemoryStream();
            await file.CopyToAsync(buffer);
            return Ok(await service.PreviewAsync(file.FileName, buffer.ToArray()));
        }
        catch (ArgumentException ex)
        {
            return BadRequest(new { message = ex.Message });
        }
    }

    /// <summary>Applies the approved rows. Rows are validated again on the server.</summary>
    [HttpPost("commit")]
    public async Task<IActionResult> Commit(ImportCommitRequest request)
    {
        try
        {
            return Ok(await service.CommitAsync(request));
        }
        catch (ArgumentException ex)
        {
            return BadRequest(new { message = ex.Message });
        }
    }
}
