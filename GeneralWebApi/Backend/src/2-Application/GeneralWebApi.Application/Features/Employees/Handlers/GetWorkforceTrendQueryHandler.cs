using GeneralWebApi.Application.Features.Employees.Queries;
using GeneralWebApi.Application.Services;
using GeneralWebApi.DTOs.Employee;
using MediatR;

namespace GeneralWebApi.Application.Features.Employees.Handlers;

public class GetWorkforceTrendQueryHandler : IRequestHandler<GetWorkforceTrendQuery, WorkforceTrendDto>
{
    private readonly IWorkforceTrendService _service;

    public GetWorkforceTrendQueryHandler(IWorkforceTrendService service)
    {
        _service = service;
    }

    public async Task<WorkforceTrendDto> Handle(GetWorkforceTrendQuery request, CancellationToken cancellationToken) =>
        await _service.GetAsync(request.Filter, request.IncludePersonal, cancellationToken);
}
