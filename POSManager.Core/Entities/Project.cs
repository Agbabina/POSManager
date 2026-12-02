namespace POSManager.Core.Entities;

/// <summary>
/// A saved PosScript project: a named script that creates categories and
/// products, adjusts stock and changes prices.
/// </summary>
public class Project
{
    public int Id { get; set; }

    public string Name { get; set; } = string.Empty;

    public string Source { get; set; } = string.Empty;

    public DateTime CreatedAt { get; set; }

    public DateTime UpdatedAt { get; set; }

    public DateTime? LastRunAt { get; set; }
}
