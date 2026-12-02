using POSManager.Core.Entities;

namespace POSManager.Core.Interfaces;

public interface IProjectRepository
{
    Task<List<Project>> GetAllAsync();
    Task<Project?> GetByIdAsync(int id);
    Task<bool> NameExistsAsync(string name, int? excludeProjectId = null);

    Task AddAsync(Project project);
    void Update(Project project);
    void Delete(Project project);
    Task SaveChangesAsync();
}
