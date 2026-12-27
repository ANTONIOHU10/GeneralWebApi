using GeneralWebApi.Application.Features.Contracts.Queries;
using GeneralWebApi.Application.Services;
using GeneralWebApi.DTOs.Contract;
using MediatR;

namespace GeneralWebApi.Application.Features.Contracts.Handlers;

public class GetContractFilesQueryHandler : IRequestHandler<GetContractFilesQuery, List<ContractFileDto>>
{
    private readonly IContractFileService _fileService;

    public GetContractFilesQueryHandler(IContractFileService fileService)
    {
        _fileService = fileService;
    }

    public async Task<List<ContractFileDto>> Handle(GetContractFilesQuery request, CancellationToken cancellationToken)
    {
        return await _fileService.GetAsync(request.ContractId, cancellationToken);
    }
}
