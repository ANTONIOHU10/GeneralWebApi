using System.Globalization;
using System.Text.RegularExpressions;
using GeneralWebApi.Domain.Entities;
using GeneralWebApi.Domain.Entities.Anagraphy;
using GeneralWebApi.Domain.Entities.Audit;
using GeneralWebApi.Domain.Entities.Documents;
using GeneralWebApi.Domain.Entities.Documents.Approvals;
using GeneralWebApi.Domain.Entities.Leave;
using GeneralWebApi.Domain.Entities.Onboarding;
using GeneralWebApi.Domain.Entities.SelfService;
using GeneralWebApi.DTOs.Employee;
using GeneralWebApi.Integration.Context;
using Microsoft.EntityFrameworkCore;

namespace GeneralWebApi.Integration.Repository.AnagraphyRepository;

/// <summary>
/// Works across all tables with data of a person. A new table with personal data must be added here
/// </summary>
public partial class DataRetentionRepository : IDataRetentionRepository
{
    // With fewer colleagues in the same job, the job itself would tell who it was
    private const int SmallestGroup = 5;

    // Searching the text of the audit log takes long when it is large
    private static readonly TimeSpan AuditSearchTimeout = TimeSpan.FromMinutes(3);

    // Names of the entities in the audit log, which come from the addresses of the API
    private static readonly string[] CleanedUpEntities = ["LeaveRequests", "Identitydocuments", "Educations", "Certifications"];

    private readonly ApplicationDbContext _context;

    public DataRetentionRepository(ApplicationDbContext context)
    {
        _context = context;
    }

    public async Task<PagedResult<DataRetentionRowDto>> GetDueAsync(DateTime cleanUpBefore, DateTime anonymizeBefore, DataRetentionSearchDto search, CancellationToken cancellationToken = default)
    {
        var due = Due(cleanUpBefore, anonymizeBefore);
        var totalCount = await due.CountAsync(cancellationToken);
        var rows = await ToRows(
                due.OrderBy(e => e.TerminationDate ?? e.DeletedAt).ThenBy(e => e.Id)
                    .Skip((search.PageNumber - 1) * search.PageSize)
                    .Take(search.PageSize),
                anonymizeBefore)
            .ToListAsync(cancellationToken);
        return new PagedResult<DataRetentionRowDto>(rows, totalCount, search.PageNumber, search.PageSize);
    }

    public Task<DataRetentionRowDto?> GetDueAsync(DateTime cleanUpBefore, DateTime anonymizeBefore, int employeeId, CancellationToken cancellationToken = default) =>
        ToRows(Due(cleanUpBefore, anonymizeBefore).Where(e => e.Id == employeeId), anonymizeBefore).FirstOrDefaultAsync(cancellationToken);

    /// <summary>
    /// Who still works here is never due, even with an old termination date: people come back
    /// </summary>
    private IQueryable<Employee> Due(DateTime cleanUpBefore, DateTime anonymizeBefore) =>
        _context.Employees.Where(e =>
            e.AnonymizedAt == null
            && (e.IsDeleted || e.EmploymentStatus == "Terminated" || e.EmploymentStatus == "Inactive")
            // Two conditions instead of ??, which could not use the indexes
            && (e.TerminationDate <= cleanUpBefore || (e.TerminationDate == null && e.DeletedAt <= cleanUpBefore))
            && (e.PersonalDataCleanedAt == null
                || e.PersonalDataCleanedAt < (e.TerminationDate ?? e.DeletedAt)
                || (e.TerminationDate ?? e.DeletedAt) <= anonymizeBefore));

    private static IQueryable<DataRetentionRowDto> ToRows(IQueryable<Employee> employees, DateTime anonymizeBefore) =>
        employees.Select(e => new DataRetentionRowDto
        {
            EmployeeId = e.Id,
            EmployeeName = e.FirstName + " " + e.LastName,
            EmployeeNumber = e.EmployeeNumber,
            DepartmentName = e.Department!.Name,
            LeftOn = DateOnly.FromDateTime((e.TerminationDate ?? e.DeletedAt)!.Value),
            Step = (e.TerminationDate ?? e.DeletedAt) <= anonymizeBefore ? DataRetentionSteps.Anonymize : DataRetentionSteps.CleanUp,
            HoldReason = e.DataHoldReason
        });

    public Task<List<User>> GetAccountsAsync(int employeeId, CancellationToken cancellationToken = default) =>
        _context.Users.AsNoTracking().Where(u => u.EmployeeId == employeeId).ToListAsync(cancellationToken);

    public async Task<bool> SetHoldAsync(int employeeId, string? reason, CancellationToken cancellationToken = default) =>
        await _context.Employees
            .Where(e => e.Id == employeeId && e.AnonymizedAt == null)
            .ExecuteUpdateAsync(s => s.SetProperty(e => e.DataHoldReason, reason), cancellationToken) > 0;

    public async Task<List<string>?> CleanUpAsync(int employeeId, string step, DateTime cleanUpBefore, DateTime anonymizeBefore, AuditLog auditLog, CancellationToken cancellationToken = default)
    {
        var anonymize = step == DataRetentionSteps.Anonymize;
        var person = await _context.Employees.AsNoTracking().FirstOrDefaultAsync(e => e.Id == employeeId, cancellationToken);
        if (person == null)
            return null;

        // Before the transaction, because it reads the whole log
        var auditLogIds = await FindAuditLogsAsync(person, anonymize, cancellationToken);

        var now = DateTime.UtcNow;
        List<string>? files = null;
        await _context.Database.CreateExecutionStrategy().ExecuteInTransactionAsync(
            async token =>
            {
                files = null; // A retry starts again
                _context.ChangeTracker.Clear();

                // First, because it locks the row: a hold or a second admin comes either before or after all of this
                var due = Due(cleanUpBefore, anonymizeBefore).Where(e => e.Id == employeeId && e.DataHoldReason == null
                    && (e.TerminationDate ?? e.DeletedAt) <= anonymizeBefore == anonymize);
                if (await due.ExecuteUpdateAsync(s => s
                        .SetProperty(e => e.PersonalDataCleanedAt, now)
                        .SetProperty(e => e.EmergencyContactName, "")
                        .SetProperty(e => e.EmergencyContactPhone, "")
                        .SetProperty(e => e.EmergencyContactRelation, "")
                        .SetProperty(e => e.Avatar, (string?)null), token) == 0)
                    return;

                files = [];
                await DeletePhotoAsync(person, files, token);
                await CleanUpAsync(employeeId, token);
                if (anonymize)
                    await AnonymizeAsync(person, now, files, token);

                await _context.Set<AuditLog>().Where(a => auditLogIds.Contains(a.Id)).ExecuteUpdateAsync(s => s
                    .SetProperty(a => a.OldValues, (string?)null)
                    .SetProperty(a => a.NewValues, (string?)null)
                    .SetProperty(a => a.ErrorMessage, (string?)null), token);

                auditLog.Id = 0;
                auditLog.CreatedAt = now;
                _context.Add(auditLog);
                await _context.SaveChangesAsync(token);
            },
            // Asked when the connection broke during the commit
            token => _context.Employees.AnyAsync(e => e.Id == employeeId && e.PersonalDataCleanedAt == now, token),
            cancellationToken);
        return files;
    }

    /// <summary>
    /// The photo is a FileDocument, the employee only has its download address
    /// </summary>
    private async Task DeletePhotoAsync(Employee person, List<string> files, CancellationToken cancellationToken)
    {
        var match = DownloadAddress().Match(person.Avatar ?? string.Empty);
        if (!match.Success || !int.TryParse(match.Groups[1].Value, out var id)
            || await _context.Employees.AnyAsync(e => e.Id != person.Id && e.Avatar == person.Avatar, cancellationToken))
            return;

        // Only pictures: the address can be typed, and must not delete another document
        var photo = _context.FileDocuments.Where(f => f.Id == id && f.FileContentType.StartsWith("image/"));
        files.AddRange(await photo.Select(f => f.FilePath).ToListAsync(cancellationToken));
        await photo.ExecuteDeleteAsync(cancellationToken);
    }

    [GeneratedRegex(@"/document/files/download/(\d+)$", RegexOptions.IgnoreCase)]
    private static partial Regex DownloadAddress();

    private async Task CleanUpAsync(int employeeId, CancellationToken cancellationToken)
    {
        await _context.IdentityDocuments.Where(d => d.EmployeeId == employeeId).ExecuteDeleteAsync(cancellationToken);
        await _context.Educations.Where(d => d.EmployeeId == employeeId).ExecuteDeleteAsync(cancellationToken);
        await _context.Certifications.Where(d => d.EmployeeId == employeeId).ExecuteDeleteAsync(cancellationToken);

        // The reasons can be about the health
        await _context.LeaveRequests.Where(l => l.EmployeeId == employeeId).ExecuteUpdateAsync(s => s
            .SetProperty(l => l.Reason, (string?)null)
            .SetProperty(l => l.RejectionReason, (string?)null), cancellationToken);
        var leaveIds = await IdsAsync(_context.LeaveRequests.Where(l => l.EmployeeId == employeeId).Select(l => l.Id), cancellationToken);
        await DeleteNotificationsAsync(nameof(LeaveRequest), leaveIds, cancellationToken);

        // The current address stays with the employee, the earlier ones are of no use
        var contactIds = await IdsAsync(_context.ContactChangeRequests.Where(r => r.EmployeeId == employeeId).Select(r => r.Id), cancellationToken);
        await DeleteNotificationsAsync(nameof(ContactChangeRequest), contactIds, cancellationToken);
        await _context.ContactChangeRequests.Where(r => r.EmployeeId == employeeId).ExecuteDeleteAsync(cancellationToken);

        foreach (var userId in await _context.Users.Where(u => u.EmployeeId == employeeId).Select(u => u.Id).ToListAsync(cancellationToken))
        {
            var id = userId.ToString(CultureInfo.InvariantCulture);
            await _context.UserSessions.Where(s => s.UserId == userId).ExecuteDeleteAsync(cancellationToken);
            await _context.RefreshTokens.Where(t => t.UserId == userId).ExecuteDeleteAsync(cancellationToken);
            await _context.PasswordResetTokens.Where(t => t.UserId == userId).ExecuteDeleteAsync(cancellationToken);
            await _context.UserTwoFactors.Where(t => t.UserId == userId).ExecuteDeleteAsync(cancellationToken);
            await _context.Tasks.Where(t => t.UserId == id).ExecuteDeleteAsync(cancellationToken);
            await _context.Notifications.Where(n => n.UserId == id).ExecuteDeleteAsync(cancellationToken);

            // The row stays, because others refer to its ID
            await _context.Users.Where(u => u.Id == userId).ExecuteUpdateAsync(s => s
                .SetProperty(u => u.Name, FormerUser(userId))
                .SetProperty(u => u.Email, $"{FormerUser(userId)}@anonymized.invalid")
                .SetProperty(u => u.PhoneNumber, (string?)null)
                .SetProperty(u => u.PasswordHash, "") // No password has this hash
                .SetProperty(u => u.Remarks, (string?)null)
                .SetProperty(u => u.EmployeeId, (int?)null)
                .SetProperty(u => u.FormerEmployeeId, employeeId)
                .SetProperty(u => u.IsActive, false)
                .SetProperty(u => u.IsDeleted, true)
                .SetProperty(u => u.DeletedAt, u => u.DeletedAt ?? DateTime.UtcNow), cancellationToken);
        }
    }

    private async Task AnonymizeAsync(Employee person, DateTime now, List<string> files, CancellationToken cancellationToken)
    {
        var id = person.Id;

        // Contracts with everything that belongs to them
        var contractIds = await IdsAsync(_context.Contracts.Where(c => c.EmployeeId == id).Select(c => c.Id), cancellationToken);
        var approvalIds = await IdsAsync(_context.ContractApprovals.Where(a => a.Contract.EmployeeId == id).Select(a => a.Id), cancellationToken);
        await DeleteNotificationsAsync(nameof(Contract), contractIds, cancellationToken);
        await DeleteNotificationsAsync(nameof(ContractApproval), approvalIds, cancellationToken);
        files.AddRange(await _context.ContractFiles.Where(f => f.Contract.EmployeeId == id).Select(f => f.FilePath).ToListAsync(cancellationToken));
        await _context.ContractFiles.Where(f => f.Contract.EmployeeId == id).ExecuteDeleteAsync(cancellationToken);
        await _context.ContractApprovalSteps.Where(s => s.ContractApproval.Contract.EmployeeId == id).ExecuteDeleteAsync(cancellationToken);
        await _context.ContractApprovals.Where(a => a.Contract.EmployeeId == id).ExecuteDeleteAsync(cancellationToken);
        await _context.Contracts.Where(c => c.EmployeeId == id).ExecuteDeleteAsync(cancellationToken);

        var checklistIds = await IdsAsync(_context.Checklists.Where(c => c.EmployeeId == id).Select(c => c.Id), cancellationToken);
        await DeleteNotificationsAsync(nameof(Checklist), checklistIds, cancellationToken);
        await _context.ChecklistItems.Where(i => i.Checklist.EmployeeId == id).ExecuteDeleteAsync(cancellationToken);
        await _context.Checklists.Where(c => c.EmployeeId == id).ExecuteDeleteAsync(cancellationToken);

        await _context.EmploymentChanges.Where(c => c.EmployeeId == id).ExecuteDeleteAsync(cancellationToken);
        await _context.EmployeeBenefits.Where(b => b.EmployeeId == id).ExecuteDeleteAsync(cancellationToken);
        await _context.ProjectAssignments.Where(a => a.EmployeeId == id).ExecuteDeleteAsync(cancellationToken);
        await _context.LeaveRequests.Where(l => l.EmployeeId == id).ExecuteDeleteAsync(cancellationToken);
        await _context.LeaveBalances.Where(b => b.EmployeeId == id).ExecuteDeleteAsync(cancellationToken);
        await _context.EmployeeRoles.Where(r => r.EmployeeId == id).ExecuteDeleteAsync(cancellationToken);
        await _context.Set<EmployeeAuditLog>().Where(a => a.EmployeeId == id).ExecuteUpdateAsync(s => s
            .SetProperty(a => a.EmployeeName, FormerEmployee(id))
            .SetProperty(a => a.EmployeeNumber, FormerNumber(id))
            .SetProperty(a => a.OldValue, (string?)null)
            .SetProperty(a => a.NewValue, (string?)null)
            .SetProperty(a => a.Details, (string?)null)
            .SetProperty(a => a.Reason, (string?)null), cancellationToken);

        // The name in what the person did or decided about others
        foreach (var userId in await _context.Users.Where(u => u.FormerEmployeeId == id).Select(u => u.Id).ToListAsync(cancellationToken))
        {
            var text = userId.ToString(CultureInfo.InvariantCulture);
            var name = FormerUser(userId);
            await _context.Set<AuditLog>().Where(a => a.UserId == text).ExecuteUpdateAsync(s => s
                .SetProperty(a => a.UserName, name)
                .SetProperty(a => a.IpAddress, "")
                .SetProperty(a => a.UserAgent, ""), cancellationToken);
            await _context.ContractApprovalSteps.Where(s => s.ApproverUserId == text)
                .ExecuteUpdateAsync(s => s.SetProperty(x => x.ApproverUserName, name), cancellationToken);
            await _context.Set<EmployeeAuditLog>().Where(a => a.UserId == text).ExecuteUpdateAsync(s => s
                .SetProperty(a => a.UserName, name)
                .SetProperty(a => a.IpAddress, ""), cancellationToken);
            await _context.Set<PermissionAuditLog>().Where(a => a.UserId == text).ExecuteUpdateAsync(s => s
                .SetProperty(a => a.UserName, name)
                .SetProperty(a => a.IpAddress, ""), cancellationToken);
            await _context.Set<PermissionAuditLog>().Where(a => a.TargetUserId == text)
                .ExecuteUpdateAsync(s => s.SetProperty(a => a.TargetUserName, name), cancellationToken);
        }

        // In the logs about direct reports only the name is replaced: the rest is about them
        var fullName = $"{person.FirstName} {person.LastName}";
        var asManager = JsonNumber("managerId", id);
        await _context.Set<AuditLog>()
            .Where(a => a.NewValues != null && a.NewValues.Contains(fullName)
                && (EF.Functions.Like(a.NewValues, asManager[0]) || EF.Functions.Like(a.NewValues, asManager[1])))
            .ExecuteUpdateAsync(s => s.SetProperty(a => a.NewValues, a => a.NewValues!.Replace(fullName, FormerEmployee(id))), cancellationToken);

        var keepsPosition = person.PositionId != null && await _context.Employees.CountAsync(
            e => e.Id != id && !e.IsDeleted && e.DepartmentId == person.DepartmentId && e.PositionId == person.PositionId,
            cancellationToken) >= SmallestGroup - 1;
        var left = person.TerminationDate ?? person.DeletedAt;

        // What is left is only good for counting: department, position, and the years of the job
        await _context.Employees.Where(e => e.Id == id).ExecuteUpdateAsync(s => s
            .SetProperty(e => e.AnonymizedAt, now)
            .SetProperty(e => e.FirstName, FormerFirstName)
            .SetProperty(e => e.LastName, FormerLastName(id))
            .SetProperty(e => e.EmployeeNumber, FormerNumber(id))
            .SetProperty(e => e.TaxCode, FormerNumber(id)) // Must be unique
            .SetProperty(e => e.Email, $"former-{id}@anonymized.invalid")
            .SetProperty(e => e.PhoneNumber, "")
            .SetProperty(e => e.Address, "")
            .SetProperty(e => e.City, "")
            .SetProperty(e => e.PostalCode, "")
            .SetProperty(e => e.Country, "")
            .SetProperty(e => e.PositionId, keepsPosition ? person.PositionId : null)
            .SetProperty(e => e.ManagerId, (int?)null)
            .SetProperty(e => e.HireDate, StartOfYear(person.HireDate))
            .SetProperty(e => e.TerminationDate, left == null ? null : StartOfYear(left.Value))
            .SetProperty(e => e.CurrentSalary, (decimal?)null)
            .SetProperty(e => e.SalaryCurrency, (string?)null)
            .SetProperty(e => e.LastSalaryIncreaseDate, (DateTime?)null)
            .SetProperty(e => e.NextSalaryIncreaseDate, (DateTime?)null)
            .SetProperty(e => e.WorkingHoursPerWeek, (int?)null)
            .SetProperty(e => e.IsManager, false)
            .SetProperty(e => e.ManagerRole, "None")
            .SetProperty(e => e.Remarks, (string?)null)
            .SetProperty(e => e.CreatedAt, StartOfYear(person.CreatedAt))
            .SetProperty(e => e.DeletedAt, person.DeletedAt == null ? null : StartOfYear(person.DeletedAt.Value))
            .SetProperty(e => e.UpdatedAt, now), cancellationToken);
    }

    /// <summary>
    /// Entries of the audit log with a copy of data of the person that is deleted in this step
    /// </summary>
    private async Task<List<int>> FindAuditLogsAsync(Employee person, bool all, CancellationToken cancellationToken)
    {
        var timeout = _context.Database.GetCommandTimeout();
        _context.Database.SetCommandTimeout(AuditSearchTimeout);
        try
        {
            var logs = _context.Set<AuditLog>().Where(a => a.OldValues != null || a.NewValues != null || a.ErrorMessage != null);
            var ofPerson = JsonNumber("employeeId", person.Id);
            var ids = await FindJsonAsync(all ? logs : logs.Where(a => CleanedUpEntities.Contains(a.EntityType)), ofPerson, cancellationToken);

            // Changes of leave are saved with the ID of the request, also when they failed
            var leaveIds = await IdsAsync(_context.LeaveRequests.Where(l => l.EmployeeId == person.Id).Select(l => l.Id), cancellationToken);
            ids.AddRange(await FindEntityAsync(logs, "LeaveRequests", leaveIds, cancellationToken));

            // The reasons of a refusal, and the address in a request that failed, which only the account leads to
            var userIds = await IdsAsync(
                _context.Users.Where(u => u.EmployeeId == person.Id || u.FormerEmployeeId == person.Id).Select(u => u.Id), cancellationToken);
            var contactIds = await IdsAsync(_context.ContactChangeRequests.Where(r => r.EmployeeId == person.Id).Select(r => r.Id), cancellationToken);
            ids.AddRange(await FindEntityAsync(logs, "ContactChanges", contactIds, cancellationToken));
            ids.AddRange(await logs.Where(a => a.EntityType == "ContactChanges" && userIds.Contains(a.UserId!)).Select(a => a.Id).ToListAsync(cancellationToken));
            if (!all)
                return ids.Distinct().ToList();

            var contractIds = await IdsAsync(_context.Contracts.Where(c => c.EmployeeId == person.Id).Select(c => c.Id), cancellationToken);
            ids.AddRange(await FindEntityAsync(logs, "Employees", [person.Id.ToString(CultureInfo.InvariantCulture)], cancellationToken));
            ids.AddRange(await FindEntityAsync(logs, "Users", userIds, cancellationToken));
            ids.AddRange(await FindEntityAsync(logs, "Contracts", contractIds, cancellationToken));
            var checklistIds = await IdsAsync(_context.Checklists.Where(c => c.EmployeeId == person.Id).Select(c => c.Id), cancellationToken);
            ids.AddRange(await FindEntityAsync(logs, "Checklists", checklistIds, cancellationToken));

            var benefitIds = await IdsAsync(_context.EmployeeBenefits.Where(b => b.EmployeeId == person.Id).Select(b => b.Id), cancellationToken);
            ids.AddRange(await FindEntityAsync(logs, "Benefits", benefitIds, cancellationToken));

            var assignmentIds = await IdsAsync(_context.ProjectAssignments.Where(a => a.EmployeeId == person.Id).Select(a => a.Id), cancellationToken);
            ids.AddRange(await FindEntityAsync(logs, "ProjectAssignments", assignmentIds, cancellationToken));

            // A new employee has no ID in the address yet
            ids.AddRange(await FindJsonAsync(logs.Where(a => a.EntityType == "Employees" && a.EntityId == "N/A"),
                JsonNumber("id", person.Id), cancellationToken));

            // Whatever else has something that only this person has
            foreach (var text in new[] { person.TaxCode, person.Email }.Where(t => !string.IsNullOrWhiteSpace(t)))
            {
                ids.AddRange(await logs
                    .Where(a => a.OldValues!.Contains(text) || a.NewValues!.Contains(text) || a.ErrorMessage!.Contains(text))
                    .Select(a => a.Id).ToListAsync(cancellationToken));
            }
            return ids.Distinct().ToList();
        }
        finally
        {
            _context.Database.SetCommandTimeout(timeout);
        }
    }

    private static Task<List<int>> FindEntityAsync(IQueryable<AuditLog> logs, string entityType, List<string> ids, CancellationToken cancellationToken) =>
        logs.Where(a => a.EntityType == entityType && ids.Contains(a.EntityId)).Select(a => a.Id).ToListAsync(cancellationToken);

    private static Task<List<int>> FindJsonAsync(IQueryable<AuditLog> logs, string[] patterns, CancellationToken cancellationToken)
    {
        var (compact, spaced) = (patterns[0], patterns[1]);
        return logs
            .Where(a => EF.Functions.Like(a.OldValues!, compact) || EF.Functions.Like(a.OldValues!, spaced)
                || EF.Functions.Like(a.NewValues!, compact) || EF.Functions.Like(a.NewValues!, spaced))
            .Select(a => a.Id).ToListAsync(cancellationToken);
    }

    /// <summary>
    /// Patterns for a number in JSON, without and with a space, that do not find 12 when looking for 1.
    /// SQL Server ignores the case, so they find both the entities and the answers of the API
    /// </summary>
    private static string[] JsonNumber(string name, int value) =>
        [$"%\"{name}\":{value}[^0-9]%", $"%\"{name}\": {value}[^0-9]%"];

    private async Task DeleteNotificationsAsync(string sourceType, List<string> sourceIds, CancellationToken cancellationToken) =>
        await _context.Notifications.Where(n => n.SourceType == sourceType && sourceIds.Contains(n.SourceId!)).ExecuteDeleteAsync(cancellationToken);

    /// <summary>
    /// As text, the way notifications and the audit log store them
    /// </summary>
    private static async Task<List<string>> IdsAsync(IQueryable<int> ids, CancellationToken cancellationToken) =>
        (await ids.ToListAsync(cancellationToken)).ConvertAll(id => id.ToString(CultureInfo.InvariantCulture));

    private const string FormerFirstName = "Former employee";
    private static string FormerLastName(int id) => $"#{id}";
    private static string FormerEmployee(int id) => $"{FormerFirstName} {FormerLastName(id)}";
    private static string FormerNumber(int id) => $"FORMER-{id}";
    private static string FormerUser(int id) => $"former-user-{id}";
    private static DateTime StartOfYear(DateTime date) => new(date.Year, 1, 1);
}
