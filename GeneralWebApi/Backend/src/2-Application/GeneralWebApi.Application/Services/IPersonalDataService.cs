using System.Security.Claims;
using GeneralWebApi.DTOs.Employee;

namespace GeneralWebApi.Application.Services;

/// <summary>
/// Who may see salaries, addresses and contracts: managers and admins, who maintain them, and everybody their own
/// </summary>
public interface IPersonalDataService
{
    bool CanSeeEverybody(ClaimsPrincipal user);

    /// <summary>
    /// The employee linked to the account
    /// </summary>
    Task<int?> GetOwnEmployeeIdAsync(ClaimsPrincipal user, CancellationToken cancellationToken = default);

    /// <summary>
    /// Empty the private fields of the employees whose data the user may not see
    /// </summary>
    Task HideAsync(ClaimsPrincipal user, IEnumerable<EmployeeDto> employees, CancellationToken cancellationToken = default);

    /// <summary>
    /// Also those who were chosen to approve the contract, whatever their role is
    /// </summary>
    Task<bool> CanSeeContractAsync(ClaimsPrincipal user, int contractId, int employeeId, CancellationToken cancellationToken = default);
}
