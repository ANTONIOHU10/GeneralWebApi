using GeneralWebApi.Application.Features.Assistant.Queries;
using GeneralWebApi.Application.Services.Assistant;
using GeneralWebApi.DTOs.Assistant;
using MediatR;

namespace GeneralWebApi.Application.Features.Assistant.Handlers;

public class AskAssistantQueryHandler : IRequestHandler<AskAssistantQuery, AssistantAnswerDto>
{
    private readonly IAssistantService _assistantService;

    public AskAssistantQueryHandler(IAssistantService assistantService)
    {
        _assistantService = assistantService;
    }

    public Task<AssistantAnswerDto> Handle(AskAssistantQuery request, CancellationToken cancellationToken) =>
        _assistantService.AskAsync(request.Asked, request.Role, cancellationToken);
}
