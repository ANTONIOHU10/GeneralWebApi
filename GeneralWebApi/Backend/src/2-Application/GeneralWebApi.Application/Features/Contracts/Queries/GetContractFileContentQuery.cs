using GeneralWebApi.DTOs.Contract;
using MediatR;

namespace GeneralWebApi.Application.Features.Contracts.Queries;

public class GetContractFileContentQuery : IRequest<ContractFileContent>
{
    public int ContractId { get; set; }
    public int Id { get; set; }
}
