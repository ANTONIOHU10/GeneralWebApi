using GeneralWebApi.Application.Features.Projects.Commands;
using GeneralWebApi.Application.Features.Projects.Queries;
using GeneralWebApi.Application.Services;
using GeneralWebApi.Domain.Entities;
using GeneralWebApi.DTOs.Projects;
using MediatR;

namespace GeneralWebApi.Application.Features.Projects.Handlers;

public class ProjectHandlers :
    IRequestHandler<SearchProjectsQuery, PagedResult<ProjectDto>>,
    IRequestHandler<GetProjectQuery, ProjectDetailDto>,
    IRequestHandler<SaveProjectCommand, ProjectSavedDto>,
    IRequestHandler<DeleteProjectCommand>,
    IRequestHandler<SaveProjectAssignmentCommand, ProjectSavedDto>,
    IRequestHandler<DeleteProjectAssignmentCommand>
{
    private readonly IProjectService _service;

    public ProjectHandlers(IProjectService service)
    {
        _service = service;
    }

    public Task<PagedResult<ProjectDto>> Handle(SearchProjectsQuery request, CancellationToken cancellationToken) =>
        _service.SearchAsync(request.SearchTerm, request.PageNumber, request.PageSize, cancellationToken);

    public Task<ProjectDetailDto> Handle(GetProjectQuery request, CancellationToken cancellationToken) =>
        _service.GetAsync(request.Id, cancellationToken);

    public Task<ProjectSavedDto> Handle(SaveProjectCommand request, CancellationToken cancellationToken) =>
        _service.SaveAsync(request.Id, request.Project, cancellationToken);

    public Task Handle(DeleteProjectCommand request, CancellationToken cancellationToken) =>
        _service.DeleteAsync(request.Id, cancellationToken);

    public Task<ProjectSavedDto> Handle(SaveProjectAssignmentCommand request, CancellationToken cancellationToken) =>
        _service.SaveAssignmentAsync(request.Id, request.Assignment, cancellationToken);

    public Task Handle(DeleteProjectAssignmentCommand request, CancellationToken cancellationToken) =>
        _service.DeleteAssignmentAsync(request.Id, cancellationToken);
}
