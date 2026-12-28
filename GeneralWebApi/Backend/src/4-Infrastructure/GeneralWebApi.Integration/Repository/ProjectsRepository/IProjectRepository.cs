using GeneralWebApi.Domain.Entities;
using GeneralWebApi.Domain.Entities.Anagraphy;
using GeneralWebApi.Domain.Entities.Projects;

namespace GeneralWebApi.Integration.Repository.ProjectsRepository;

/// <summary>
/// The part of what an employee costs that belongs to a project: one value for each month from its start
/// </summary>
public record AssignmentCost(int ProjectId, int AssignmentId, decimal[] Salaries, decimal[] Benefits);

public enum AssignmentSaveResult
{
    Saved,
    ChangedBySomeoneElse,
    MoreThanAllTime
}

public interface IProjectRepository
{
    /// <summary>The latest first, with the assignments but without the employees</summary>
    Task<PagedResult<Project>> SearchAsync(string? name, int pageNumber, int pageSize, CancellationToken cancellationToken = default);

    /// <summary>With the assignments, the employees and their departments. Not for changes</summary>
    Task<Project?> GetAsync(int id, CancellationToken cancellationToken = default);

    /// <param name="projects">With their assignments</param>
    Task<List<AssignmentCost>> GetCostsAsync(IReadOnlyCollection<Project> projects, CancellationToken cancellationToken = default);

    /// <summary>With the assignments</summary>
    Task<Project?> FindAsync(int id, CancellationToken cancellationToken = default);
    Task<ProjectAssignment?> FindAssignmentAsync(int id, CancellationToken cancellationToken = default);
    Task<Employee?> FindEmployeeAsync(int id, CancellationToken cancellationToken = default);
    Task<bool> IsNameUsedAsync(string name, int? exceptId, CancellationToken cancellationToken = default);
    void Add(Project project);

    /// <returns>False if someone else has changed it since the given version, or uses the name</returns>
    Task<bool> TrySaveAsync(Project project, int version, CancellationToken cancellationToken = default);

    /// <summary>
    /// Saves a new or changed assignment, if the employee has the time. Two at the same moment wait for each other
    /// </summary>
    Task<AssignmentSaveResult> TrySaveAsync(ProjectAssignment assignment, int version, CancellationToken cancellationToken = default);

    /// <summary>
    /// Saves an assignment that is marked as deleted
    /// </summary>
    /// <returns>False if someone else has changed it at the same time</returns>
    Task<bool> TryDeleteAsync(ProjectAssignment assignment, CancellationToken cancellationToken = default);
}
