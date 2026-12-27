using GeneralWebApi.DTOs.SelfService;
using MediatR;

namespace GeneralWebApi.Application.Features.SelfService.Commands;

public class CreateContactChangeCommand : IRequest<ContactChangeSavedDto>
{
    public int UserId { get; set; }
    public ContactDetailsDto Wanted { get; set; } = null!;
}
