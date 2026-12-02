namespace POSManager.Application.DTOs.Projects;

public record SaveProjectRequest(string Name, string Source);

public record ProjectResponse(
    int Id,
    string Name,
    string Source,
    DateTime CreatedAt,
    DateTime UpdatedAt,
    DateTime? LastRunAt);
