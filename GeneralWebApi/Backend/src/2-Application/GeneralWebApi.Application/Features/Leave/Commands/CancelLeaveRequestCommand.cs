using GeneralWebApi.DTOs.Leave;
using MediatR;

namespace GeneralWebApi.Application.Features.Leave.Commands;

public class CancelLeaveRequestCommand : IRequest<LeaveRequestDto>
{
    public int Id { get; set; }
    public int UserId { get; set; }
    public bool IsAdmin { get; set; }
}
