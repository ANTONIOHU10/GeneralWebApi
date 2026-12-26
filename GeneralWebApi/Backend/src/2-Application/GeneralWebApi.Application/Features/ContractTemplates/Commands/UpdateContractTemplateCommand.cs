using GeneralWebApi.DTOs.ContractTemplate;
using MediatR;

namespace GeneralWebApi.Application.Features.ContractTemplates.Commands;

public class UpdateContractTemplateCommand : IRequest<ContractTemplateDto>
{
    public int Id { get; set; }
    public UpdateContractTemplateDto UpdateDto { get; set; } = null!;
}
