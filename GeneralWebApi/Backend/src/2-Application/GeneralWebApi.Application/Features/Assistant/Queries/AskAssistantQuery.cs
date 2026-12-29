using GeneralWebApi.DTOs.Assistant;
using MediatR;

namespace GeneralWebApi.Application.Features.Assistant.Queries;

public class AskAssistantQuery : IRequest<AssistantAnswerDto>
{
    public AskAssistantDto Asked { get; set; } = new();
    public int UserId { get; set; }
    public string? Role { get; set; }
}
