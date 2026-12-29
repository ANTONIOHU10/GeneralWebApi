using GeneralWebApi.Domain.Entities;
using GeneralWebApi.DTOs.Leave;

namespace GeneralWebApi.Application.Services;

public interface ILeaveService
{
    Task<MyLeaveDto> GetMineAsync(int userId, CancellationToken cancellationToken = default);

    /// <summary>
    /// Requests that the user can approve or reject: those of the direct reports, all of them for an admin
    /// </summary>
    Task<PagedResult<LeaveRequestDto>> GetPendingAsync(int userId, bool isAdmin, LeaveListDto listDto, CancellationToken cancellationToken = default);

    /// <summary>
    /// Approved requests that the same people can still cancel, because the leave has not started
    /// </summary>
    Task<PagedResult<LeaveRequestDto>> GetUpcomingAsync(int userId, bool isAdmin, LeaveListDto listDto, CancellationToken cancellationToken = default);

    /// <summary>
    /// Leave of the direct reports with any status; of everybody for an admin
    /// </summary>
    Task<PagedResult<LeaveSearchRowDto>> SearchAsync(int userId, bool isAdmin, LeaveSearchDto searchDto, CancellationToken cancellationToken = default);

    /// <summary>
    /// Annual leave of an employee, this year and the next one. Empty if the user is neither the employee,
    /// nor the direct manager, nor an admin.
    /// </summary>
    Task<List<LeaveBalanceDto>> GetBalancesAsync(int employeeId, int userId, bool isAdmin, CancellationToken cancellationToken = default);

    Task<LeaveRequestDto> CreateAsync(int userId, CreateLeaveRequestDto createDto, CancellationToken cancellationToken = default);

    /// <summary>
    /// The same checks without saving. Null when the account is not linked to an employee.
    /// </summary>
    Task<LeavePreviewDto?> PreviewAsync(int userId, CreateLeaveRequestDto createDto, CancellationToken cancellationToken = default);

    Task<LeaveRequestDto> WithdrawAsync(int id, int userId, CancellationToken cancellationToken = default);
    Task<LeaveRequestDto> ApproveAsync(int id, int userId, bool isAdmin, CancellationToken cancellationToken = default);
    Task<LeaveRequestDto> RejectAsync(int id, int userId, bool isAdmin, string reason, CancellationToken cancellationToken = default);
    Task<LeaveRequestDto> CancelAsync(int id, int userId, bool isAdmin, CancellationToken cancellationToken = default);
}
