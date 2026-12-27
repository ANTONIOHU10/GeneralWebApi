using GeneralWebApi.Application.Features.DataRetention.Commands;
using GeneralWebApi.Application.Services;
using GeneralWebApi.DTOs.Employee;
using MediatR;

namespace GeneralWebApi.Application.Features.DataRetention.Handlers;

public class CleanUpPersonalDataCommandHandler : IRequestHandler<CleanUpPersonalDataCommand, CleanUpResultDto>
{
    private readonly IDataRetentionService _retentionService;

    public CleanUpPersonalDataCommandHandler(IDataRetentionService retentionService)
    {
        _retentionService = retentionService;
    }

    public Task<CleanUpResultDto> Handle(CleanUpPersonalDataCommand request, CancellationToken cancellationToken) =>
        _retentionService.CleanUpAsync(request.EmployeeId, request.Step, request.AuditLog, cancellationToken);
}
