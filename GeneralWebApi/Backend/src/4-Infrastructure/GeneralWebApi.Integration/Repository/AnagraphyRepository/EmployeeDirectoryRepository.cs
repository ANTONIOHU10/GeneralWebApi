using System.Linq.Expressions;
using GeneralWebApi.Domain.Entities;
using GeneralWebApi.Domain.Entities.Anagraphy;
using GeneralWebApi.DTOs.Employee;
using GeneralWebApi.Integration.Context;
using Microsoft.EntityFrameworkCore;

namespace GeneralWebApi.Integration.Repository.AnagraphyRepository;

public class EmployeeDirectoryRepository(ApplicationDbContext context) : IEmployeeDirectoryRepository
{
    // Who has one of these left, also without a termination date
    private static readonly string[] LeftStatuses = ["Terminated", "Inactive", "Retired"];

    public async Task<PagedResult<EmployeeDirectoryRowDto>> FindAsync(string? name, int? departmentId, string? position, int maxResults, CancellationToken cancellationToken = default)
    {
        var today = DateTime.Today;
        var employees = Employed(departmentId, today);
        foreach (var word in (name ?? string.Empty).Split(' ', StringSplitOptions.RemoveEmptyEntries))
            employees = employees.Where(e => e.FirstName.Contains(word) || e.LastName.Contains(word));
        if (position != null)
            employees = employees.Where(e => e.Position != null && e.Position.Title.Contains(position));

        var total = await employees.CountAsync(cancellationToken);
        var rows = await employees
            .OrderBy(e => e.LastName).ThenBy(e => e.FirstName).ThenBy(e => e.Id)
            .Take(maxResults)
            .Select(e => new EmployeeDirectoryRowDto(
                e.Id,
                e.FirstName + " " + e.LastName,
                e.Department != null ? e.Department.Name : null,
                e.Position != null ? e.Position.Title : null,
                e.Manager != null && !e.Manager.IsDeleted ? e.Manager.FirstName + " " + e.Manager.LastName : null,
                e.Email,
                e.HireDate > today ? e.HireDate : null))
            .ToListAsync(cancellationToken);
        return new PagedResult<EmployeeDirectoryRowDto>(rows, total, 1, maxResults);
    }

    public async Task<EmployeeMissingDataDto> GetMissingDataAsync(string? information, int? departmentId, int maxResults, CancellationToken cancellationToken = default)
    {
        var employees = Employed(departmentId, DateTime.Today).Select(e => new Gaps
        {
            Id = e.Id,
            FirstName = e.FirstName,
            LastName = e.LastName,
            Department = e.Department != null ? e.Department.Name : null,
            NoPhone = e.PhoneNumber == "",
            NoAddress = e.Address == "" || e.City == "",
            NoEmergencyContact = e.EmergencyContactName == "" || e.EmergencyContactPhone == "",
            NoTaxCode = e.TaxCode == "",
            NoDepartment = e.DepartmentId == null,
            NoPosition = e.PositionId == null
        });
        Expression<Func<Gaps, bool>> isMissing = information switch
        {
            null => e => e.NoPhone || e.NoAddress || e.NoEmergencyContact || e.NoTaxCode || e.NoDepartment || e.NoPosition,
            EmployeeInformation.Phone => e => e.NoPhone,
            EmployeeInformation.Address => e => e.NoAddress,
            EmployeeInformation.EmergencyContact => e => e.NoEmergencyContact,
            EmployeeInformation.TaxCode => e => e.NoTaxCode,
            EmployeeInformation.Department => e => e.NoDepartment,
            EmployeeInformation.Position => e => e.NoPosition,
            _ => throw new ArgumentOutOfRangeException(nameof(information))
        };
        var incomplete = employees.Where(isMissing);

        var counts = await incomplete.GroupBy(_ => 1).Select(g => new
        {
            Total = g.Count(),
            Phone = g.Sum(e => e.NoPhone ? 1 : 0),
            Address = g.Sum(e => e.NoAddress ? 1 : 0),
            EmergencyContact = g.Sum(e => e.NoEmergencyContact ? 1 : 0),
            TaxCode = g.Sum(e => e.NoTaxCode ? 1 : 0),
            Department = g.Sum(e => e.NoDepartment ? 1 : 0),
            Position = g.Sum(e => e.NoPosition ? 1 : 0)
        }).SingleOrDefaultAsync(cancellationToken);
        if (counts == null)
            return new EmployeeMissingDataDto(0, [], []);

        var rows = await incomplete.OrderBy(e => e.LastName).ThenBy(e => e.FirstName).ThenBy(e => e.Id).Take(maxResults).ToListAsync(cancellationToken);
        NamedCountDto[] all =
        [
            new(EmployeeInformation.Phone, counts.Phone),
            new(EmployeeInformation.Address, counts.Address),
            new(EmployeeInformation.EmergencyContact, counts.EmergencyContact),
            new(EmployeeInformation.TaxCode, counts.TaxCode),
            new(EmployeeInformation.Department, counts.Department),
            new(EmployeeInformation.Position, counts.Position)
        ];
        // Asked for one information, the others would only distract
        bool IsAsked(string name) => information == null || information == name;
        return new EmployeeMissingDataDto(
            counts.Total,
            all.Where(c => c.Count > 0 && IsAsked(c.Name)).ToList(),
            rows.Select(e => new EmployeeMissingDataRowDto(e.Id, $"{e.FirstName} {e.LastName}", e.Department, e.GetNames().Where(IsAsked).ToList())).ToList());
    }

    private IQueryable<Employee> Employed(int? departmentId, DateTime today) =>
        context.Employees.AsNoTracking().Where(e => !e.IsDeleted && e.IsActive
            && (departmentId == null || e.DepartmentId == departmentId)
            && (e.TerminationDate >= today || (e.TerminationDate == null && !LeftStatuses.Contains(e.EmploymentStatus))));

    private sealed class Gaps
    {
        public int Id { get; init; }
        public string FirstName { get; init; } = string.Empty;
        public string LastName { get; init; } = string.Empty;
        public string? Department { get; init; }
        public bool NoPhone { get; init; }
        public bool NoAddress { get; init; }
        public bool NoEmergencyContact { get; init; }
        public bool NoTaxCode { get; init; }
        public bool NoDepartment { get; init; }
        public bool NoPosition { get; init; }

        public IEnumerable<string> GetNames()
        {
            if (NoPhone) yield return EmployeeInformation.Phone;
            if (NoAddress) yield return EmployeeInformation.Address;
            if (NoEmergencyContact) yield return EmployeeInformation.EmergencyContact;
            if (NoTaxCode) yield return EmployeeInformation.TaxCode;
            if (NoDepartment) yield return EmployeeInformation.Department;
            if (NoPosition) yield return EmployeeInformation.Position;
        }
    }
}
