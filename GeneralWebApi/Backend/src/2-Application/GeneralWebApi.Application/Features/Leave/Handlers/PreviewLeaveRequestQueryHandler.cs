using GeneralWebApi.Application.Features.Leave.Queries;
using GeneralWebApi.Application.Services;
using GeneralWebApi.DTOs.Leave;
using MediatR;

namespace GeneralWebApi.Application.Features.Leave.Handlers;

public class PreviewLeaveRequestQueryHandler : IRequestHandler<PreviewLeaveRequestQuery, LeavePreviewDto?>
{
    private readonly ILeaveService _leaveService;

    public PreviewLeaveRequestQueryHandler(ILeaveService leaveService)
    {
        _leaveService = leaveService;
    }

    public Task<LeavePreviewDto?> Handle(PreviewLeaveRequestQuery request, CancellationToken cancellationToken) =>
        _leaveService.PreviewAsync(request.UserId, request.CreateDto, cancellationToken);
}
