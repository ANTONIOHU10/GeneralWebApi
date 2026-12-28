using GeneralWebApi.DTOs.Employee;
using MediatR;

namespace GeneralWebApi.Application.Features.Employees.Queries;

public record GetWorkforceTrendQuery(WorkforceTrendFilter Filter, bool IncludePersonal) : IRequest<WorkforceTrendDto>;
