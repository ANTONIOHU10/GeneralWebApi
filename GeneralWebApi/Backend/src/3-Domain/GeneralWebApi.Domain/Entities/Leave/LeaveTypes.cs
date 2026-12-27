namespace GeneralWebApi.Domain.Entities.Leave;

public static class LeaveTypes
{
    public const string Annual = "Annual";
    public const string Sick = "Sick";
    public const string Unpaid = "Unpaid";

    public static readonly string[] All = [Annual, Sick, Unpaid];
}
