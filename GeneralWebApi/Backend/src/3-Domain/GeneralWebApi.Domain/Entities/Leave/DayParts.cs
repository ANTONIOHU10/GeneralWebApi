namespace GeneralWebApi.Domain.Entities.Leave;

/// <summary>
/// Which half of the day a request of one day is for. Null for whole days
/// </summary>
public static class DayParts
{
    public const string Morning = "Morning";
    public const string Afternoon = "Afternoon";

    public static readonly string[] All = [Morning, Afternoon];
}
