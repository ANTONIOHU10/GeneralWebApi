using GeneralWebApi.DTOs.Onboarding;
using MediatR;

namespace GeneralWebApi.Application.Features.Onboarding.Commands;

public class AddChecklistItemCommand : IRequest<ChecklistChangedDto>
{
    public int Id { get; set; }
    public AddChecklistItemDto ItemDto { get; set; } = null!;
}
