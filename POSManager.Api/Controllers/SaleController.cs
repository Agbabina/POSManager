using Microsoft.AspNetCore.Mvc;
using POSManager.Application.DTOs.Sales;
using POSManager.Application.Services;

namespace POSManager.Api.Controllers;

[ApiController]
[Route("api/[controller]")]
public class SaleController(SaleService service) : ControllerBase
{
    [HttpPost("checkout")]
    public async Task<IActionResult> Checkout(CreateSaleRequest request)
    {
        try
        {
            var sale = await service.CheckoutAsync(request);
            return CreatedAtAction(nameof(GetById), new { id = sale.Id }, sale);
        }
        catch (ArgumentException ex)
        {
            return BadRequest(new { message = ex.Message });
        }
        catch (InvalidOperationException ex)
        {
            return Conflict(new { message = ex.Message });
        }
    }

    [HttpGet]
    public async Task<IActionResult> GetAll(
        [FromQuery] DateTime? from,
        [FromQuery] DateTime? to)
    {
        try { return Ok(await service.GetAllAsync(from, to)); }
        catch (ArgumentException ex) { return BadRequest(new { message = ex.Message }); }
    }

    [HttpGet("{id:int}")]
    public async Task<IActionResult> GetById(int id)
    {
        try
        {
            var sale = await service.GetByIdAsync(id);
            return sale is null ? NotFound() : Ok(sale);
        }
        catch (ArgumentException ex) { return BadRequest(new { message = ex.Message }); }
    }

    [HttpGet("receipt/{receiptNumber}")]
    public async Task<IActionResult> GetByReceiptNumber(string receiptNumber)
    {
        try
        {
            var sale = await service.GetByReceiptNumberAsync(receiptNumber);
            return sale is null ? NotFound() : Ok(sale);
        }
        catch (ArgumentException ex) { return BadRequest(new { message = ex.Message }); }
    }
}
