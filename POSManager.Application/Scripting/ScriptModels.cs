namespace POSManager.Application.Scripting;

/// <summary>A problem found while reading a PosScript. Line and column are 1-based.</summary>
public record ScriptDiagnostic(int Line, int Column, int Length, string Severity, string Message)
{
    public const string ErrorSeverity = "error";
    public const string WarningSeverity = "warning";
}

public enum StockAction
{
    In = 1,
    Out = 2,
    Set = 3
}

public abstract record ScriptStatement(int Line);

public sealed record CategoryStatement(int Line, string Name, string? Description)
    : ScriptStatement(Line);

public sealed record ProductStatement(
    int Line,
    string Name,
    string? Barcode,
    string? PLU,
    decimal PurchasePrice,
    decimal SellingPrice,
    int Stock,
    string? Category,
    bool Quick) : ScriptStatement(Line);

public sealed record StockStatement(
    int Line,
    string Target,
    StockAction Action,
    int Quantity,
    string? Note) : ScriptStatement(Line);

public sealed record PriceStatement(
    int Line,
    string Target,
    decimal Price,
    decimal? Cost) : ScriptStatement(Line);

public sealed record QuickStatement(int Line, string Target, bool Enabled)
    : ScriptStatement(Line);

public sealed record DeactivateStatement(int Line, string Target)
    : ScriptStatement(Line);

public sealed record ScriptParseResult(
    List<ScriptStatement> Statements,
    List<ScriptDiagnostic> Diagnostics)
{
    public bool HasErrors =>
        Diagnostics.Any(d => d.Severity == ScriptDiagnostic.ErrorSeverity);
}
