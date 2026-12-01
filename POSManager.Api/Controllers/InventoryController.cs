using Microsoft.AspNetCore.Mvc;
using POSManager.Application.DTOs.Inventory;
using POSManager.Application.Services;

namespace POSManager.Api.Controllers;

[ApiController]
[Route("api/[controller]")]
public class InventoryController(InventoryService service) : ControllerBase
{
    [HttpPost("products/{productId:int}/adjust")]
    public async Task<IActionResult> AdjustStock(int productId, AdjustStockRequest request)
    {
        try { return Ok(await service.AdjustStockAsync(productId, request)); }
        catch (ArgumentException ex) { return BadRequest(new { message = ex.Message }); }
        catch (KeyNotFoundException ex) { return NotFound(new { message = ex.Message }); }
        catch (InvalidOperationException ex) { return Conflict(new { message = ex.Message }); }
    }

    [HttpGet("movements")]
    public async Task<IActionResult> GetMovements(
        [FromQuery] int? productId, [FromQuery] DateTime? from, [FromQuery] DateTime? to)
    {
        try { return Ok(await service.GetMovementsAsync(productId, from, to)); }
        catch (ArgumentException ex) { return BadRequest(new { message = ex.Message }); }
    }

    [HttpGet("low-stock")]
    public async Task<IActionResult> GetLowStock([FromQuery] int threshold = 5)
    {
        try { return Ok(await service.GetLowStockAsync(threshold)); }
        catch (ArgumentException ex) { return BadRequest(new { message = ex.Message }); }
    }
}
