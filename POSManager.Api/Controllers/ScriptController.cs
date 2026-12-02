using Microsoft.AspNetCore.Mvc;
using POSManager.Application.DTOs.Scripts;
using POSManager.Application.Scripting;

namespace POSManager.Api.Controllers;

/// <summary>Check and run PosScript without saving it as a project.</summary>
[ApiController]
[Route("api/[controller]")]
public class ScriptController(ScriptRunner runner) : ControllerBase
{
    [HttpPost("validate")]
    public IActionResult Validate(ScriptRequest request) =>
        Ok(runner.Validate(request.Source));

    [HttpPost("run")]
    public async Task<IActionResult> Run(ScriptRunRequest request) =>
        Ok(await runner.RunAsync(request.Source, request.DryRun));
}
