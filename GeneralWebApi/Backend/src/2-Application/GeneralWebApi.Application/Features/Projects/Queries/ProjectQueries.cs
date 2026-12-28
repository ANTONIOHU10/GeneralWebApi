using GeneralWebApi.Domain.Entities;
using GeneralWebApi.DTOs.Projects;
using MediatR;

namespace GeneralWebApi.Application.Features.Projects.Queries;

public record SearchProjectsQuery(string? SearchTerm, int PageNumber, int PageSize) : IRequest<PagedResult<ProjectDto>>;

public record GetProjectQuery(int Id) : IRequest<ProjectDetailDto>;
