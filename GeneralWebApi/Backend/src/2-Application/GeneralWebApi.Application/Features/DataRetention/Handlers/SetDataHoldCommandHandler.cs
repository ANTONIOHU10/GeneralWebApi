using GeneralWebApi.Application.Features.DataRetention.Commands;
using GeneralWebApi.Application.Services;
using MediatR;

namespace GeneralWebApi.Application.Features.DataRetention.Handlers;

public class SetDataHoldCommandHandler : IRequestHandler<SetDataHoldCommand, Unit>
{
    private readonly IDataRetentionService _retentionService;

    public SetDataHoldCommandHandler(IDataRetentionService retentionService)
    {
        _retentionService = retentionService;
    }

    public async Task<Unit> Handle(SetDataHoldCommand request, CancellationToken cancellationToken)
    {
        await _retentionService.SetHoldAsync(request.EmployeeId, request.Reason, cancellationToken);
        return Unit.Value;
    }
}
