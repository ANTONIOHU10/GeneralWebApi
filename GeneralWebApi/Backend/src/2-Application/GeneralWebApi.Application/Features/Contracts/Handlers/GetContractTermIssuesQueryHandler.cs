using GeneralWebApi.Application.Features.Contracts.Queries;
using GeneralWebApi.Application.Services;
using GeneralWebApi.DTOs.Contract;
using MediatR;

namespace GeneralWebApi.Application.Features.Contracts.Handlers;

public class GetContractTermIssuesQueryHandler : IRequestHandler<GetContractTermIssuesQuery, List<ContractTermIssue>>
{
    private readonly IContractService _contractService;

    public GetContractTermIssuesQueryHandler(IContractService contractService)
    {
        _contractService = contractService;
    }

    public Task<List<ContractTermIssue>> Handle(GetContractTermIssuesQuery request, CancellationToken cancellationToken) =>
        request.Terms != null
            ? _contractService.CheckTermsAsync(request.Terms, cancellationToken)
            : _contractService.CheckTermsAsync(request.ContractId, request.Renewed, cancellationToken);
}
