using Microsoft.AspNetCore.Mvc;
using POSManager.Application.Services;

namespace POSManager.Api.Controllers;

[ApiController]
[Route("api/[controller]")]
public class ReportController(ReportService service) : ControllerBase
{
    /// <summary>
    /// Revenue, profit, daily totals, top products and payment mix. <c>from</c> is inclusive and
    /// <c>to</c> is exclusive. <c>offsetMinutes</c> is the caller's UTC offset (Lagos is 60) so
    /// that days line up with the shop's local days.
    /// </summary>
    [HttpGet("sales-summary")]
    public async Task<IActionResult> SalesSummary(
        [FromQuery] DateTime? from,
        [FromQuery] DateTime? to,
        [FromQuery] int offsetMinutes = 0)
    {
        try { return Ok(await service.GetSalesSummaryAsync(from, to, offsetMinutes)); }
        catch (ArgumentException ex) { return BadRequest(new { message = ex.Message }); }
    }

    [HttpGet("inventory-valuation")]
    public async Task<IActionResult> InventoryValuation() =>
        Ok(await service.GetInventoryValuationAsync());
}
