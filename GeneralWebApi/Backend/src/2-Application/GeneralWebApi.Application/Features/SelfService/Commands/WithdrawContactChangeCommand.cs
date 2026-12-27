using GeneralWebApi.DTOs.SelfService;
using MediatR;

namespace GeneralWebApi.Application.Features.SelfService.Commands;

public class WithdrawContactChangeCommand : IRequest<ContactChangeSavedDto>
{
    public int Id { get; set; }
    public int UserId { get; set; }
}
