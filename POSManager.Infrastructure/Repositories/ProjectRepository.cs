using Microsoft.EntityFrameworkCore;
using POSManager.Core.Entities;
using POSManager.Core.Interfaces;
using POSManager.Infrastructure.Persistence;

namespace POSManager.Infrastructure.Repositories;

public class ProjectRepository(AppDbContext context) : IProjectRepository
{
    public Task<List<Project>> GetAllAsync() =>
        context.Projects.AsNoTracking()
            .OrderByDescending(p => p.UpdatedAt)
            .ToListAsync();

    public Task<Project?> GetByIdAsync(int id) =>
        context.Projects.FirstOrDefaultAsync(p => p.Id == id);

    public Task<bool> NameExistsAsync(string name, int? excludeProjectId = null) =>
        context.Projects.AnyAsync(p =>
            p.Name.ToLower() == name.ToLower() &&
            (excludeProjectId == null || p.Id != excludeProjectId));

    public Task AddAsync(Project project) =>
        context.Projects.AddAsync(project).AsTask();

    public void Update(Project project) => context.Projects.Update(project);

    public void Delete(Project project) => context.Projects.Remove(project);

    public Task SaveChangesAsync() => context.SaveChangesAsync();
}
