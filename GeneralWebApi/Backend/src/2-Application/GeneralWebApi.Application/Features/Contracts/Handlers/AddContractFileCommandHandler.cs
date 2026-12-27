using GeneralWebApi.Application.Features.Contracts.Commands;
using GeneralWebApi.Application.Services;
using GeneralWebApi.DTOs.Contract;
using MediatR;

namespace GeneralWebApi.Application.Features.Contracts.Handlers;

public class AddContractFileCommandHandler : IRequestHandler<AddContractFileCommand, ContractFileDto>
{
    private readonly IContractFileService _fileService;

    public AddContractFileCommandHandler(IContractFileService fileService)
    {
        _fileService = fileService;
    }

    public async Task<ContractFileDto> Handle(AddContractFileCommand request, CancellationToken cancellationToken)
    {
        return await _fileService.AddAsync(request.ContractId, request.FileName, request.Content, cancellationToken);
    }
}
