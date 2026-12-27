using GeneralWebApi.Domain.Entities.SelfService;
using GeneralWebApi.DTOs.SelfService;

namespace GeneralWebApi.Integration.Repository.SelfServiceRepository;

public interface IContactChangeRepository
{
    Task<ContactDetailsDto?> GetCurrentAsync(int employeeId, CancellationToken cancellationToken = default);

    /// <summary>
    /// The latest first
    /// </summary>
    Task<List<ContactChangeDto>> GetByEmployeeAsync(int employeeId, CancellationToken cancellationToken = default);

    /// <summary>
    /// The oldest first
    /// </summary>
    /// <param name="exceptEmployeeId">Nobody decides on an own request</param>
    Task<List<PendingContactChangeDto>> GetPendingAsync(int? exceptEmployeeId, CancellationToken cancellationToken = default);

    /// <summary>
    /// With its employee, tracked
    /// </summary>
    Task<ContactChangeRequest?> FindAsync(int id, CancellationToken cancellationToken = default);

    /// <returns>False if the employee already has an open request</returns>
    Task<bool> TryAddAsync(ContactChangeRequest request, CancellationToken cancellationToken = default);

    /// <summary>
    /// Saves the request together with its employee
    /// </summary>
    /// <returns>False if somebody else changed the request after it was read</returns>
    Task<bool> TrySaveAsync(ContactChangeRequest request, CancellationToken cancellationToken = default);
}
