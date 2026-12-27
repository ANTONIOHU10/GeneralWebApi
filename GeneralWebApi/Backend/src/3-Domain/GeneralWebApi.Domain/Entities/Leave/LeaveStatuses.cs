namespace GeneralWebApi.Domain.Entities.Leave;

/// <summary>
/// A request starts as Pending. Approved leave can be cancelled until it starts; the other statuses are final
/// </summary>
public static class LeaveStatuses
{
    public const string Pending = "Pending";
    public const string Approved = "Approved";
    public const string Rejected = "Rejected";
    public const string Withdrawn = "Withdrawn";
    public const string Cancelled = "Cancelled";
}
