using GeneralWebApi.DTOs.Contract;
using MediatR;

namespace GeneralWebApi.Application.Features.Contracts.Queries;

public class GetContractFilesQuery : IRequest<List<ContractFileDto>>
{
    public int ContractId { get; set; }
}
