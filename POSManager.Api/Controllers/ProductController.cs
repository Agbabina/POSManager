using Microsoft.AspNetCore.Mvc;
using POSManager.Application.DTOs.Products;
using POSManager.Application.Services;

namespace POSManager.Api.Controllers;

[ApiController]
[Route("api/[controller]")]
public class ProductController(ProductService service) : ControllerBase
{
    [HttpGet]
    public async Task<IActionResult> GetAll() => Ok(await service.GetAllAsync());

    [HttpGet("{id:int}")]
    public async Task<IActionResult> GetById(int id)
    {
        var product = await service.GetByIdAsync(id);
        return product is null ? NotFound() : Ok(product);
    }

    [HttpGet("barcode/{barcode}")]
    public async Task<IActionResult> GetByBarcode(string barcode)
    {
        var product = await service.GetByBarcodeAsync(barcode);
        return product is null ? NotFound() : Ok(product);
    }

    [HttpGet("quick-access")]
    public async Task<IActionResult> GetQuickAccess() => Ok(await service.GetQuickAccessAsync());

    [HttpPatch("{id:int}/quick-access")]
    public async Task<IActionResult> SetQuickAccess(int id, [FromQuery] bool enabled)
    {
        var result = await service.SetQuickAccessAsync(id, enabled);
        return result ? NoContent() : NotFound();
    }

    [HttpGet("search")]
    public async Task<IActionResult> Search([FromQuery] string term) =>
        Ok(await service.SearchByNameAsync(term));

    [HttpPost]
    public async Task<IActionResult> Create(CreateProductRequest request)
    {
        try
        {
            var product = await service.CreateAsync(request);
            return CreatedAtAction(nameof(GetById), new { id = product.Id }, product);
        }
        catch (ArgumentException ex) { return BadRequest(new { message = ex.Message }); }
    }

    [HttpPut("{id:int}")]
    public async Task<IActionResult> Update(int id, UpdateProductRequest request)
    {
        try
        {
            var product = await service.UpdateAsync(id, request);
            return product is null ? NotFound() : Ok(product);
        }
        catch (ArgumentException ex) { return BadRequest(new { message = ex.Message }); }
    }

    // DELETE is intentionally a soft delete so historical sales and stock records remain valid.
    [HttpDelete("{id:int}")]
    public async Task<IActionResult> Delete(int id)
    {
        var result = await service.DeactivateAsync(id);
        return result ? NoContent() : NotFound();
    }

    [HttpPatch("{id:int}/deactivate")]
    public async Task<IActionResult> Deactivate(int id)
    {
        var result = await service.DeactivateAsync(id);
        return result ? NoContent() : NotFound();
    }
}