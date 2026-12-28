using GeneralWebApi.Domain.Entities;
using GeneralWebApi.DTOs.Projects;

namespace GeneralWebApi.Application.Services;

public interface IProjectService
{
    Task<PagedResult<ProjectDto>> SearchAsync(string? name, int pageNumber, int pageSize, CancellationToken cancellationToken = default);
    Task<ProjectDetailDto> GetAsync(int id, CancellationToken cancellationToken = default);

    /// <param name="id">Null for a new one</param>
    Task<ProjectSavedDto> SaveAsync(int? id, SaveProjectDto dto, CancellationToken cancellationToken = default);
    Task DeleteAsync(int id, CancellationToken cancellationToken = default);

    /// <param name="id">Null for a new one</param>
    Task<ProjectSavedDto> SaveAssignmentAsync(int? id, SaveProjectAssignmentDto dto, CancellationToken cancellationToken = default);
    Task DeleteAssignmentAsync(int id, CancellationToken cancellationToken = default);
}
