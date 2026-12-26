using GeneralWebApi.Application.Features.ContractTemplates.Commands;
using GeneralWebApi.Application.Services;
using GeneralWebApi.DTOs.ContractTemplate;
using MediatR;

namespace GeneralWebApi.Application.Features.ContractTemplates.Handlers;

public class UpdateContractTemplateCommandHandler : IRequestHandler<UpdateContractTemplateCommand, ContractTemplateDto>
{
    private readonly IContractTemplateService _service;

    public UpdateContractTemplateCommandHandler(IContractTemplateService service)
    {
        _service = service;
    }

    public async Task<ContractTemplateDto> Handle(UpdateContractTemplateCommand request, CancellationToken cancellationToken)
    {
        return await _service.UpdateAsync(request.Id, request.UpdateDto, cancellationToken);
    }
}
