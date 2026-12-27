using GeneralWebApi.Application.Features.Contracts.Queries;
using GeneralWebApi.Application.Services;
using GeneralWebApi.DTOs.Contract;
using MediatR;

namespace GeneralWebApi.Application.Features.Contracts.Handlers;

public class GetContractFileContentQueryHandler : IRequestHandler<GetContractFileContentQuery, ContractFileContent>
{
    private readonly IContractFileService _fileService;

    public GetContractFileContentQueryHandler(IContractFileService fileService)
    {
        _fileService = fileService;
    }

    public async Task<ContractFileContent> Handle(GetContractFileContentQuery request, CancellationToken cancellationToken)
    {
        return await _fileService.OpenAsync(request.ContractId, request.Id, cancellationToken);
    }
}
