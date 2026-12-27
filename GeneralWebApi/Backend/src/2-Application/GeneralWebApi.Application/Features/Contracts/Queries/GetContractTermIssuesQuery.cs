using GeneralWebApi.DTOs.Contract;
using MediatR;

namespace GeneralWebApi.Application.Features.Contracts.Queries;

/// <summary>
/// What the law has against the given terms, or against a saved contract
/// </summary>
public class GetContractTermIssuesQuery : IRequest<List<ContractTermIssue>>
{
    public ContractTermsDto? Terms { get; set; }
    public int ContractId { get; set; }

    /// <summary>Check the saved contract as it would be after its renewal</summary>
    public bool Renewed { get; set; }
}
