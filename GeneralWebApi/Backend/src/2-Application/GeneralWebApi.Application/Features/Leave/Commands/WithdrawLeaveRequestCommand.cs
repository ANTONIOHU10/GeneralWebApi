using GeneralWebApi.DTOs.Leave;
using MediatR;

namespace GeneralWebApi.Application.Features.Leave.Commands;

public class WithdrawLeaveRequestCommand : IRequest<LeaveRequestDto>
{
    public int Id { get; set; }
    public int UserId { get; set; }
}
