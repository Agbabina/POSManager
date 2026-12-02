using Microsoft.AspNetCore.Mvc;
using POSManager.Application.DTOs.Projects;
using POSManager.Application.Services;

namespace POSManager.Api.Controllers;

/// <summary>Saved PosScript projects.</summary>
[ApiController]
[Route("api/[controller]")]
public class ProjectController(ProjectService service) : ControllerBase
{
    [HttpGet]
    public async Task<IActionResult> GetAll() => Ok(await service.GetAllAsync());

    [HttpGet("{id:int}")]
    public async Task<IActionResult> GetById(int id)
    {
        var project = await service.GetByIdAsync(id);
        return project is null ? NotFound() : Ok(project);
    }

    [HttpPost]
    public async Task<IActionResult> Create(SaveProjectRequest request)
    {
        try
        {
            var project = await service.CreateAsync(request);
            return CreatedAtAction(nameof(GetById), new { id = project.Id }, project);
        }
        catch (ArgumentException ex) { return BadRequest(new { message = ex.Message }); }
    }

    [HttpPut("{id:int}")]
    public async Task<IActionResult> Update(int id, SaveProjectRequest request)
    {
        try
        {
            var project = await service.UpdateAsync(id, request);
            return project is null ? NotFound() : Ok(project);
        }
        catch (ArgumentException ex) { return BadRequest(new { message = ex.Message }); }
    }

    [HttpDelete("{id:int}")]
    public async Task<IActionResult> Delete(int id) =>
        await service.DeleteAsync(id) ? NoContent() : NotFound();

    /// <summary>Runs a saved project. Defaults to a dry run that changes nothing.</summary>
    [HttpPost("{id:int}/run")]
    public async Task<IActionResult> Run(int id, [FromQuery] bool dryRun = true)
    {
        var result = await service.RunAsync(id, dryRun);
        return result is null ? NotFound() : Ok(result);
    }
}
