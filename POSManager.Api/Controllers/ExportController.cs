using Microsoft.AspNetCore.Mvc;
using POSManager.Application.Services;

namespace POSManager.Api.Controllers;

/// <summary>CSV downloads: products, sales and a blank import template.</summary>
[ApiController]
[Route("api/[controller]")]
public class ExportController(ExportService service) : ControllerBase
{
    [HttpGet("products")]
    public async Task<IActionResult> Products() => ToFile(await service.ExportProductsAsync());

    [HttpGet("sales")]
    public async Task<IActionResult> Sales([FromQuery] DateTime? from, [FromQuery] DateTime? to)
    {
        if (from.HasValue && to.HasValue && from.Value >= to.Value)
            return BadRequest(new { message = "The end date must be later than the start date." });

        return ToFile(await service.ExportSalesAsync(from, to));
    }

    [HttpGet("import-template")]
    public IActionResult ImportTemplate() => ToFile(service.ImportTemplate());

    private FileContentResult ToFile(ExportFile file) =>
        File(file.Content, file.ContentType, file.FileName);
}
