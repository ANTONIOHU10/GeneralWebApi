using GeneralWebApi.DTOs.Leave;
using MediatR;

namespace GeneralWebApi.Application.Features.Leave.Commands;

public class CreateLeaveRequestCommand : IRequest<LeaveRequestDto>
{
    public int UserId { get; set; }
    public CreateLeaveRequestDto CreateDto { get; set; } = null!;
}
