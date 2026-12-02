using POSManager.Application.Scripting;

namespace POSManager.Application.DTOs.Scripts;

public record ScriptRequest(string Source);

/// <summary>DryRun defaults to true so nothing is changed unless the caller asks for it.</summary>
public record ScriptRunRequest(string Source, bool DryRun = true);

public record ScriptValidationResponse(
    bool Valid,
    int StatementCount,
    List<ScriptDiagnostic> Diagnostics);

public record ScriptStepResult(
    int Line,
    string Statement,
    string Outcome,
    string? Message);

public record ScriptRunResponse(
    bool Success,
    bool DryRun,
    List<ScriptDiagnostic> Diagnostics,
    List<ScriptStepResult> Results,
    int Succeeded,
    int Failed,
    int NotRun);
