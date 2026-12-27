using GeneralWebApi.DTOs.SelfService;
using MediatR;

namespace GeneralWebApi.Application.Features.SelfService.Queries;

public class GetMyContactChangesQuery : IRequest<MyContactChangesDto>
{
    public int UserId { get; set; }
}
