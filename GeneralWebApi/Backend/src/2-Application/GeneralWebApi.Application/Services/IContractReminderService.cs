namespace GeneralWebApi.Application.Services;

public interface IContractReminderService
{
    /// <summary>
    /// Remind the admins and managers, who can renew, of the active contracts whose reminder day has come. Once per contract,
    /// until its end or reminder day changes
    /// </summary>
    Task SendDueAsync(CancellationToken cancellationToken = default);
}
