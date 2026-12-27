using GeneralWebApi.DTOs.Leave;
using MediatR;

namespace GeneralWebApi.Application.Features.Leave.Queries;

public class GetMyLeaveQuery : IRequest<MyLeaveDto>
{
    public int UserId { get; set; }
}
