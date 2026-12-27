using GeneralWebApi.DTOs.SelfService;

namespace GeneralWebApi.Application.Services;

/// <summary>
/// Employees ask for a new phone number or address, HR decides
/// </summary>
public interface IContactChangeService
{
    Task<MyContactChangesDto> GetMineAsync(int userId, CancellationToken cancellationToken = default);
    Task<List<PendingContactChangeDto>> GetPendingAsync(int userId, CancellationToken cancellationToken = default);

    /// <param name="wanted">All details as they should be; only what differs is requested</param>
    Task<ContactChangeSavedDto> CreateAsync(int userId, ContactDetailsDto wanted, CancellationToken cancellationToken = default);
    Task<ContactChangeSavedDto> WithdrawAsync(int id, int userId, CancellationToken cancellationToken = default);
    Task<ContactChangeSavedDto> ApproveAsync(int id, int userId, CancellationToken cancellationToken = default);
    Task<ContactChangeSavedDto> RejectAsync(int id, int userId, string reason, CancellationToken cancellationToken = default);
}
