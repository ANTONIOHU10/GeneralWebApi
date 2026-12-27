using MediatR;

namespace GeneralWebApi.Application.Features.Contracts.Commands;

public class DeleteContractFileCommand : IRequest
{
    public int ContractId { get; set; }
    public int Id { get; set; }
}
