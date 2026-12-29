namespace GeneralWebApi.DTOs.Employee;

/// <summary>What everybody may know about a colleague: nothing private, also not the phone number</summary>
/// <param name="StartsOn">Only for who has not started yet</param>
public record EmployeeDirectoryRowDto(int Id, string Name, string? Department, string? Position, string? Manager, string Email, DateTime? StartsOn);

/// <summary>Names of <see cref="EmployeeMissingDataRowDto.Missing"/>: what an employee record should have but can be saved without</summary>
public static class EmployeeInformation
{
    public const string Phone = "Phone";
    public const string Address = "Address";
    public const string EmergencyContact = "EmergencyContact";
    public const string TaxCode = "TaxCode";
    public const string Department = "Department";
    public const string Position = "Position";

    public static readonly string[] All = [Phone, Address, EmergencyContact, TaxCode, Department, Position];
}

/// <summary>Says what is missing, never what is there</summary>
public record EmployeeMissingDataRowDto(int Id, string Name, string? Department, List<string> Missing);

/// <param name="Counts">How many employees miss each information, without those that nobody misses</param>
/// <param name="Rows">Only the first employees</param>
public record EmployeeMissingDataDto(int Total, List<NamedCountDto> Counts, List<EmployeeMissingDataRowDto> Rows);
