using GeneralWebApi.DTOs.Projects;
using MediatR;

namespace GeneralWebApi.Application.Features.Projects.Commands;

/// <param name="Id">Null for a new one</param>
public record SaveProjectCommand(int? Id, SaveProjectDto Project) : IRequest<ProjectSavedDto>;

public record DeleteProjectCommand(int Id) : IRequest;

/// <param name="Id">Null for a new one</param>
public record SaveProjectAssignmentCommand(int? Id, SaveProjectAssignmentDto Assignment) : IRequest<ProjectSavedDto>;

public record DeleteProjectAssignmentCommand(int Id) : IRequest;
