using GeneralWebApi.DTOs.Contract;
using MediatR;

namespace GeneralWebApi.Application.Features.Contracts.Commands;

public class AddContractFileCommand : IRequest<ContractFileDto>
{
    public int ContractId { get; set; }
    public string FileName { get; set; } = string.Empty;
    public Stream Content { get; set; } = null!;
}
