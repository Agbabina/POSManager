using POSManager.Application.DTOs.Projects;
using POSManager.Application.DTOs.Scripts;
using POSManager.Application.Scripting;
using POSManager.Core.Entities;
using POSManager.Core.Interfaces;

namespace POSManager.Application.Services;

/// <summary>Saves, loads and runs named PosScript projects.</summary>
public class ProjectService(IProjectRepository repository, ScriptRunner runner)
{
    public async Task<List<ProjectResponse>> GetAllAsync() =>
        (await repository.GetAllAsync()).Select(Map).ToList();

    public async Task<ProjectResponse?> GetByIdAsync(int id)
    {
        var project = await repository.GetByIdAsync(id);
        return project is null ? null : Map(project);
    }

    public async Task<ProjectResponse> CreateAsync(SaveProjectRequest request)
    {
        var (name, source) = Validate(request);

        if (await repository.NameExistsAsync(name))
            throw new ArgumentException("A project with this name already exists.");

        var now = DateTime.UtcNow;
        var project = new Project
        {
            Name = name,
            Source = source,
            CreatedAt = now,
            UpdatedAt = now
        };

        await repository.AddAsync(project);
        await repository.SaveChangesAsync();
        return Map(project);
    }

    public async Task<ProjectResponse?> UpdateAsync(int id, SaveProjectRequest request)
    {
        var project = await repository.GetByIdAsync(id);
        if (project is null) return null;

        var (name, source) = Validate(request);

        if (await repository.NameExistsAsync(name, id))
            throw new ArgumentException("A project with this name already exists.");

        project.Name = name;
        project.Source = source;
        project.UpdatedAt = DateTime.UtcNow;

        repository.Update(project);
        await repository.SaveChangesAsync();
        return Map(project);
    }

    public async Task<bool> DeleteAsync(int id)
    {
        var project = await repository.GetByIdAsync(id);
        if (project is null) return false;

        repository.Delete(project);
        await repository.SaveChangesAsync();
        return true;
    }

    public async Task<ScriptRunResponse?> RunAsync(int id, bool dryRun)
    {
        var project = await repository.GetByIdAsync(id);
        if (project is null) return null;

        var result = await runner.RunAsync(project.Source, dryRun);

        if (!dryRun && result.Succeeded > 0)
        {
            project.LastRunAt = DateTime.UtcNow;
            repository.Update(project);
            await repository.SaveChangesAsync();
        }

        return result;
    }

    private static (string Name, string Source) Validate(SaveProjectRequest request)
    {
        var name = request.Name?.Trim() ?? string.Empty;
        var source = request.Source ?? string.Empty;

        if (name.Length == 0)
            throw new ArgumentException("Give the project a name.");

        if (name.Length > 120)
            throw new ArgumentException("The project name is longer than 120 characters.");

        if (string.IsNullOrWhiteSpace(source))
            throw new ArgumentException("The script is empty.");

        if (source.Length > ScriptParser.MaxSourceLength)
            throw new ArgumentException($"The script is longer than {ScriptParser.MaxSourceLength:N0} characters.");

        return (name, source);
    }

    private static ProjectResponse Map(Project project) => new(
        project.Id, project.Name, project.Source,
        project.CreatedAt, project.UpdatedAt, project.LastRunAt);
}
