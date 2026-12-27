using GeneralWebApi.Application.Features.Leave.Queries;
using GeneralWebApi.Application.Services;
using GeneralWebApi.DTOs.Leave;
using MediatR;

namespace GeneralWebApi.Application.Features.Leave.Handlers;

public class GetMyLeaveQueryHandler : IRequestHandler<GetMyLeaveQuery, MyLeaveDto>
{
    private readonly ILeaveService _leaveService;

    public GetMyLeaveQueryHandler(ILeaveService leaveService)
    {
        _leaveService = leaveService;
    }

    public async Task<MyLeaveDto> Handle(GetMyLeaveQuery request, CancellationToken cancellationToken)
    {
        return await _leaveService.GetMineAsync(request.UserId, cancellationToken);
    }
}
