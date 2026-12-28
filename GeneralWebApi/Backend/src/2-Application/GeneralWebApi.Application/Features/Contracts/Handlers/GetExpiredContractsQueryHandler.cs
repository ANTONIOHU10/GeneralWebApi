using GeneralWebApi.Application.Features.Contracts.Queries;
using GeneralWebApi.Application.Services;
using GeneralWebApi.Domain.Entities;
using GeneralWebApi.DTOs.Contract;
using MediatR;

namespace GeneralWebApi.Application.Features.Contracts.Handlers;

public class GetExpiredContractsQueryHandler : IRequestHandler<GetExpiredContractsQuery, PagedResult<ContractDto>>
{
    private readonly IContractService _contractService;

    public GetExpiredContractsQueryHandler(IContractService contractService)
    {
        _contractService = contractService;
    }

    public async Task<PagedResult<ContractDto>> Handle(GetExpiredContractsQuery request, CancellationToken cancellationToken)
    {
        return await _contractService.GetExpiredContractsAsync(request.PageNumber, request.PageSize, request.SortBy, request.SortDescending, cancellationToken);
    }
}

