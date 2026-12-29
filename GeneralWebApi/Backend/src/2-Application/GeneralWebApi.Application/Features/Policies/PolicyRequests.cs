using GeneralWebApi.Application.Services.Assistant;
using GeneralWebApi.DTOs.Policies;
using MediatR;

namespace GeneralWebApi.Application.Features.Policies;

public record GetPoliciesQuery : IRequest<List<CompanyPolicyRowDto>>;

public record GetPolicyQuery(int Id) : IRequest<CompanyPolicyDto>;

/// <param name="Id">Null for a new one</param>
public record SavePolicyCommand(int? Id, SaveCompanyPolicyDto Policy, string UserId) : IRequest<CompanyPolicyDto>;

public record DeletePolicyCommand(int Id, string UserId) : IRequest;

public class PolicyHandlers(ICompanyPolicyService policies) :
    IRequestHandler<GetPoliciesQuery, List<CompanyPolicyRowDto>>,
    IRequestHandler<GetPolicyQuery, CompanyPolicyDto>,
    IRequestHandler<SavePolicyCommand, CompanyPolicyDto>,
    IRequestHandler<DeletePolicyCommand>
{
    public Task<List<CompanyPolicyRowDto>> Handle(GetPoliciesQuery request, CancellationToken cancellationToken) => policies.GetAllAsync(cancellationToken);
    public Task<CompanyPolicyDto> Handle(GetPolicyQuery request, CancellationToken cancellationToken) => policies.GetAsync(request.Id, cancellationToken);
    public Task<CompanyPolicyDto> Handle(SavePolicyCommand request, CancellationToken cancellationToken) => policies.SaveAsync(request.Id, request.Policy, request.UserId, cancellationToken);
    public Task Handle(DeletePolicyCommand request, CancellationToken cancellationToken) => policies.DeleteAsync(request.Id, request.UserId, cancellationToken);
}
