using System.Security.Claims;
using GeneralWebApi.Domain.Enums;
using GeneralWebApi.DTOs.Employee;
using GeneralWebApi.Integration.Repository.BasesRepository;
using GeneralWebApi.Integration.Repository.DocumentsRepository.Approvals;

namespace GeneralWebApi.Application.Services;

public class PersonalDataService : IPersonalDataService
{
    private readonly IUserRepository _userRepository;
    private readonly IContractApprovalRepository _approvalRepository;

    public PersonalDataService(IUserRepository userRepository, IContractApprovalRepository approvalRepository)
    {
        _userRepository = userRepository;
        _approvalRepository = approvalRepository;
    }

    public bool CanSeeEverybody(ClaimsPrincipal user) =>
        user.IsInRole(nameof(Role.Admin)) || user.IsInRole(nameof(Role.Manager));

    public async Task<int?> GetOwnEmployeeIdAsync(ClaimsPrincipal user, CancellationToken cancellationToken = default) =>
        int.TryParse(GetUserId(user), out var userId)
            ? (await _userRepository.GetUserWithEmployeeAsync(userId, cancellationToken))?.EmployeeId
            : null;

    public async Task HideAsync(ClaimsPrincipal user, IEnumerable<EmployeeDto> employees, CancellationToken cancellationToken = default)
    {
        if (CanSeeEverybody(user))
            return;

        var ownId = await GetOwnEmployeeIdAsync(user, cancellationToken);
        foreach (var employee in employees.Where(e => e.Id != ownId))
        {
            employee.PersonalDataHidden = true;
            employee.CurrentSalary = null;
            employee.SalaryCurrency = null;
            employee.LastSalaryIncreaseDate = null;
            employee.NextSalaryIncreaseDate = null;
            employee.ContractType = null;
            employee.ContractEndDate = null;
            employee.Address = string.Empty;
            employee.City = string.Empty;
            employee.PostalCode = string.Empty;
            employee.Country = string.Empty;
            employee.EmergencyContactName = string.Empty;
            employee.EmergencyContactPhone = string.Empty;
            employee.EmergencyContactRelation = string.Empty;
            employee.TaxCode = string.Empty;
            employee.Remarks = null;
        }
    }

    public async Task<bool> CanSeeContractAsync(ClaimsPrincipal user, int contractId, int employeeId, CancellationToken cancellationToken = default)
    {
        if (CanSeeEverybody(user) || await GetOwnEmployeeIdAsync(user, cancellationToken) == employeeId)
            return true;

        var roles = user.FindAll(ClaimTypes.Role).Select(c => c.Value).ToArray();
        return await _approvalRepository.IsApproverAsync(contractId, GetUserId(user), roles, cancellationToken);
    }

    private static string GetUserId(ClaimsPrincipal user) => user.FindFirst(ClaimTypes.NameIdentifier)?.Value ?? string.Empty;
}
