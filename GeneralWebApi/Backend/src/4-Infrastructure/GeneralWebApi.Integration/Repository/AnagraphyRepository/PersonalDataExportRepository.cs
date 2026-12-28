using System.Globalization;
using System.Text.RegularExpressions;
using GeneralWebApi.Domain.Entities.Audit;
using GeneralWebApi.DTOs.Employee;
using GeneralWebApi.Integration.Context;
using Microsoft.EntityFrameworkCore;

namespace GeneralWebApi.Integration.Repository.AnagraphyRepository;

/// <summary>
/// Reads across all tables with data of a person. A new table with personal data must be added here
/// </summary>
public partial class PersonalDataExportRepository : IPersonalDataExportRepository
{
    private readonly ApplicationDbContext _context;

    public PersonalDataExportRepository(ApplicationDbContext context)
    {
        _context = context;
    }

    public async Task<PersonalDataExportDto?> GetAsync(int employeeId, CancellationToken cancellationToken = default)
    {
        var employee = await _context.Employees
            .Where(e => e.Id == employeeId)
            .Select(e => new ExportedEmployee
            {
                Id = e.Id,
                EmployeeNumber = e.EmployeeNumber,
                FirstName = e.FirstName,
                LastName = e.LastName,
                TaxCode = e.TaxCode,
                Email = e.Email,
                PhoneNumber = e.PhoneNumber,
                Address = e.Address,
                PostalCode = e.PostalCode,
                City = e.City,
                Country = e.Country,
                EmergencyContactName = e.EmergencyContactName,
                EmergencyContactPhone = e.EmergencyContactPhone,
                EmergencyContactRelation = e.EmergencyContactRelation,
                Department = e.Department!.Name,
                Position = e.Position!.Title,
                Manager = e.Manager == null ? null : e.Manager.FirstName + " " + e.Manager.LastName,
                ManagerRole = e.ManagerRole,
                EmploymentStatus = e.EmploymentStatus,
                EmploymentType = e.EmploymentType,
                WorkingHoursPerWeek = e.WorkingHoursPerWeek,
                HireDate = e.HireDate,
                TerminationDate = e.TerminationDate,
                Salary = e.CurrentSalary,
                SalaryCurrency = e.SalaryCurrency,
                LastSalaryIncreaseDate = e.LastSalaryIncreaseDate,
                NextSalaryIncreaseDate = e.NextSalaryIncreaseDate,
                Remarks = e.Remarks,
                DataHoldReason = e.DataHoldReason,
                CreatedAt = e.CreatedAt,
                DeletedAt = e.DeletedAt
            })
            .FirstOrDefaultAsync(cancellationToken);
        if (employee == null)
            return null;
        employee.PhotoStoragePath = await GetPhotoPathAsync(employeeId, cancellationToken);

        var data = new PersonalDataExportDto
        {
            Employee = employee,
            EmploymentHistory = await _context.EmploymentChanges
                .Where(c => c.EmployeeId == employeeId)
                .OrderBy(c => c.EffectiveDate).ThenBy(c => c.Id)
                .Select(c => new ExportedChange
                {
                    EffectiveDate = c.EffectiveDate,
                    Department = c.Department!.Name,
                    Position = c.Position!.Title,
                    Manager = c.Manager == null ? null : c.Manager.FirstName + " " + c.Manager.LastName,
                    EmploymentStatus = c.EmploymentStatus,
                    EmploymentType = c.EmploymentType,
                    Salary = c.Salary,
                    SalaryCurrency = c.SalaryCurrency,
                    RecordedAt = c.CreatedAt
                })
                .ToListAsync(cancellationToken),
            Benefits = await _context.EmployeeBenefits
                .Where(b => b.EmployeeId == employeeId)
                .OrderBy(b => b.StartDate).ThenBy(b => b.Id)
                .Select(b => new ExportedBenefit
                {
                    Name = b.BenefitType.Name,
                    Kind = b.BenefitType.Kind,
                    Amount = b.Amount,
                    Quantity = b.Quantity,
                    Currency = b.Currency,
                    StartDate = b.StartDate,
                    EndDate = b.EndDate,
                    Note = b.Note,
                    CreatedAt = b.CreatedAt,
                    DeletedAt = b.DeletedAt
                })
                .ToListAsync(cancellationToken),
            Projects = await _context.ProjectAssignments
                .Where(a => a.EmployeeId == employeeId)
                .OrderBy(a => a.StartDate).ThenBy(a => a.Id)
                .Select(a => new ExportedProject
                {
                    Name = a.Project.Name,
                    Percent = a.Percent,
                    StartDate = a.StartDate,
                    EndDate = a.EndDate,
                    CreatedAt = a.CreatedAt,
                    DeletedAt = a.DeletedAt
                })
                .ToListAsync(cancellationToken),
            Contracts = await GetContractsAsync(employeeId, cancellationToken),
            LeaveRequests = await _context.LeaveRequests
                .Where(l => l.EmployeeId == employeeId)
                .OrderBy(l => l.StartDate).ThenBy(l => l.Id)
                .Select(l => new ExportedLeaveRequest
                {
                    Type = l.Type,
                    StartDate = l.StartDate,
                    EndDate = l.EndDate,
                    DayPart = l.DayPart,
                    WorkingDays = l.WorkingDays,
                    Reason = l.Reason,
                    Status = l.Status,
                    DecidedAt = l.DecidedAt,
                    RejectionReason = l.RejectionReason,
                    CreatedAt = l.CreatedAt,
                    DeletedAt = l.DeletedAt
                })
                .ToListAsync(cancellationToken),
            LeaveBalances = await _context.LeaveBalances
                .Where(b => b.EmployeeId == employeeId)
                .OrderBy(b => b.Year)
                .Select(b => new ExportedLeaveBalance { Year = b.Year, EntitledDays = b.EntitledDays, UsedDays = b.UsedDays })
                .ToListAsync(cancellationToken),
            ContactChanges = await _context.ContactChangeRequests
                .Where(r => r.EmployeeId == employeeId)
                .OrderBy(r => r.Id)
                .Select(r => new ExportedContactChange
                {
                    RequestedAt = r.CreatedAt,
                    PhoneNumber = r.PhoneNumber,
                    Address = r.Address,
                    City = r.City,
                    PostalCode = r.PostalCode,
                    Country = r.Country,
                    Status = r.Status,
                    DecidedAt = r.DecidedAt,
                    RejectionReason = r.RejectionReason,
                    DeletedAt = r.DeletedAt
                })
                .ToListAsync(cancellationToken),
            Checklists = await _context.Checklists
                .Where(c => c.EmployeeId == employeeId)
                .OrderBy(c => c.Id)
                .Select(c => new ExportedChecklist
                {
                    Kind = c.Kind,
                    ReferenceDate = c.ReferenceDate,
                    DeletedAt = c.DeletedAt,
                    Items = c.Items.OrderBy(i => i.DueDate).ThenBy(i => i.Id).Select(i => new ExportedChecklistItem
                    {
                        Title = i.Title ?? i.Key!,
                        DueDate = i.DueDate,
                        CompletedAt = i.CompletedAt,
                        DeletedAt = i.DeletedAt
                    }).ToList()
                })
                .ToListAsync(cancellationToken),
            Education = await _context.Educations
                .Where(e => e.EmployeeId == employeeId)
                .OrderBy(e => e.StartDate)
                .Select(e => new ExportedEducation
                {
                    Institution = e.Institution,
                    Degree = e.Degree,
                    FieldOfStudy = e.FieldOfStudy,
                    StartDate = e.StartDate,
                    EndDate = e.EndDate,
                    Grade = e.Grade,
                    Description = e.Description,
                    DeletedAt = e.DeletedAt
                })
                .ToListAsync(cancellationToken),
            Certifications = await _context.Certifications
                .Where(c => c.EmployeeId == employeeId)
                .OrderBy(c => c.IssueDate)
                .Select(c => new ExportedCertification
                {
                    Name = c.Name,
                    IssuingOrganization = c.IssuingOrganization,
                    IssueDate = c.IssueDate,
                    ExpiryDate = c.ExpiryDate,
                    CredentialId = c.CredentialId,
                    CredentialUrl = c.CredentialUrl,
                    Notes = c.Notes,
                    DeletedAt = c.DeletedAt
                })
                .ToListAsync(cancellationToken),
            IdentityDocuments = await _context.IdentityDocuments
                .Where(d => d.EmployeeId == employeeId)
                .OrderBy(d => d.IssueDate)
                .Select(d => new ExportedIdentityDocument
                {
                    DocumentType = d.DocumentType,
                    DocumentNumber = d.DocumentNumber,
                    IssueDate = d.IssueDate,
                    ExpirationDate = d.ExpirationDate,
                    IssuingAuthority = d.IssuingAuthority,
                    IssuingPlace = d.IssuingPlace,
                    IssuingState = d.IssuingState,
                    IssuingCountry = d.IssuingCountry,
                    Notes = d.Notes,
                    DeletedAt = d.DeletedAt
                })
                .ToListAsync(cancellationToken),
            Roles = await _context.EmployeeRoles
                .Where(r => r.EmployeeId == employeeId)
                .OrderBy(r => r.AssignedDate)
                .Select(r => new ExportedRole
                {
                    Name = r.Role.Name,
                    AssignedDate = r.AssignedDate,
                    ExpiryDate = r.ExpiryDate,
                    DeletedAt = r.DeletedAt
                })
                .ToListAsync(cancellationToken),
            Accounts = await _context.Users
                .Where(u => u.EmployeeId == employeeId)
                .Select(u => new ExportedAccount
                {
                    Id = u.Id,
                    Username = u.Name,
                    Email = u.Email,
                    PhoneNumber = u.PhoneNumber,
                    Role = u.Role,
                    TwoFactorEnabledAt = _context.UserTwoFactors.Where(t => t.UserId == u.Id).Select(t => t.EnabledAt).FirstOrDefault(),
                    CreatedAt = u.CreatedAt,
                    DeletedAt = u.DeletedAt
                })
                .ToListAsync(cancellationToken)
        };

        foreach (var account in data.Accounts)
            await AddAccountDataAsync(data, account.Id, cancellationToken);
        return data;
    }

    private async Task<string?> GetPhotoPathAsync(int employeeId, CancellationToken cancellationToken)
    {
        // The photo is a FileDocument, the employee only has its download address
        var url = await _context.Employees.Where(e => e.Id == employeeId).Select(e => e.Avatar).FirstOrDefaultAsync(cancellationToken);
        var match = DownloadAddress().Match(url ?? string.Empty);
        return match.Success && int.TryParse(match.Groups[1].Value, out var id)
            ? await _context.FileDocuments
                .Where(f => f.Id == id && !f.IsDeleted && f.FileContentType.StartsWith("image/"))
                .Select(f => f.FilePath)
                .FirstOrDefaultAsync(cancellationToken)
            : null;
    }

    [GeneratedRegex(@"/document/files/download/(\d+)$", RegexOptions.IgnoreCase)]
    private static partial Regex DownloadAddress();

    private async Task<List<ExportedContract>> GetContractsAsync(int employeeId, CancellationToken cancellationToken)
    {
        var contracts = await _context.Contracts
            .Where(c => c.EmployeeId == employeeId)
            .OrderBy(c => c.StartDate)
            .Select(c => new ExportedContract
            {
                Id = c.Id,
                ContractType = c.ContractType,
                StartDate = c.StartDate,
                EndDate = c.EndDate,
                Status = c.Status,
                Salary = c.Salary,
                Notes = c.Notes,
                RenewalReminderDate = c.RenewalReminderDate,
                CollectiveAgreement = c.CollectiveAgreement,
                JobLevel = c.JobLevel,
                ProbationLength = c.ProbationLength,
                ProbationUnit = c.ProbationUnit,
                FixedTermReason = c.FixedTermReason,
                FixedTermReasonDetails = c.FixedTermReasonDetails,
                IsSeasonal = c.IsSeasonal,
                ExtensionCount = c.ExtensionCount,
                CreatedAt = c.CreatedAt,
                DeletedAt = c.DeletedAt
            })
            .ToListAsync(cancellationToken);

        var approvals = await _context.ContractApprovals
            .Where(a => a.Contract.EmployeeId == employeeId)
            .OrderBy(a => a.RequestedAt)
            .Select(a => new
            {
                a.ContractId,
                Approval = new ExportedApproval
                {
                    Status = a.Status,
                    RequestedAt = a.RequestedAt,
                    Comments = a.Comments,
                    ApprovedAt = a.ApprovedAt,
                    RejectedAt = a.RejectedAt,
                    RejectionReason = a.RejectionReason,
                    Steps = a.ApprovalSteps.OrderBy(s => s.StepOrder).Select(s => new ExportedApprovalStep
                    {
                        Name = s.StepName,
                        Status = s.Status,
                        Comments = s.Comments,
                        ProcessedAt = s.ProcessedAt
                    }).ToList()
                }
            })
            .ToListAsync(cancellationToken);

        var files = await _context.ContractFiles
            .Where(f => f.Contract.EmployeeId == employeeId)
            .OrderBy(f => f.Id)
            .Select(f => new
            {
                f.ContractId,
                File = new ExportedFile
                {
                    Id = f.Id,
                    FileName = f.FileName,
                    Size = f.Size,
                    CreatedAt = f.CreatedAt,
                    DeletedAt = f.DeletedAt,
                    StoragePath = f.FilePath
                }
            })
            .ToListAsync(cancellationToken);

        foreach (var contract in contracts)
        {
            contract.Approvals = approvals.Where(a => a.ContractId == contract.Id).Select(a => a.Approval).ToList();
            contract.Files = files.Where(f => f.ContractId == contract.Id).Select(f => f.File).ToList();
        }
        return contracts;
    }

    private async Task AddAccountDataAsync(PersonalDataExportDto data, int userId, CancellationToken cancellationToken)
    {
        // These tables store the user ID as text
        var id = userId.ToString(CultureInfo.InvariantCulture);

        data.Tasks.AddRange(await _context.Tasks
            .Where(t => t.UserId == id)
            .OrderBy(t => t.Id)
            .Select(t => new ExportedTask
            {
                Title = t.Title,
                Description = t.Description,
                Status = t.Status,
                Priority = t.Priority,
                Category = t.Category,
                DueDate = t.DueDate,
                CompletedAt = t.CompletedAt,
                EstimatedHours = t.EstimatedHours,
                ActualHours = t.ActualHours,
                CreatedAt = t.CreatedAt,
                DeletedAt = t.DeletedAt
            })
            .ToListAsync(cancellationToken));

        data.Notifications.AddRange(await _context.Notifications
            .Where(n => n.UserId == id)
            .OrderBy(n => n.Id)
            .Select(n => new ExportedNotification
            {
                Type = n.Type,
                SourceType = n.SourceType,
                CreatedAt = n.CreatedAt,
                ReadAt = n.ReadAt
            })
            .ToListAsync(cancellationToken));

        data.Sessions.AddRange(await _context.UserSessions
            .Where(s => s.UserId == userId)
            .OrderBy(s => s.CreatedAt)
            .Select(s => new ExportedSession
            {
                Type = "Session",
                CreatedAt = s.CreatedAt,
                LastUsedAt = s.LastAccessedAt,
                IpAddress = s.CreatedFromIp,
                UserAgent = s.CreatedFromUserAgent
            })
            .ToListAsync(cancellationToken));
        data.Sessions.AddRange(await _context.RefreshTokens
            .Where(t => t.UserId == userId)
            .OrderBy(t => t.CreatedAt)
            .Select(t => new ExportedSession
            {
                Type = "RefreshToken",
                CreatedAt = t.CreatedAt,
                LastUsedAt = t.LastUsedAt,
                IpAddress = t.CreatedFromIp,
                UserAgent = t.CreatedFromUserAgent
            })
            .ToListAsync(cancellationToken));
        data.Sessions.AddRange(await _context.PasswordResetTokens
            .Where(t => t.UserId == userId)
            .OrderBy(t => t.CreatedAt)
            .Select(t => new ExportedSession
            {
                Type = "PasswordReset",
                CreatedAt = t.CreatedAt,
                LastUsedAt = t.UsedAt,
                IpAddress = t.RequestedFromIp,
                UserAgent = t.RequestedFromUserAgent
            })
            .ToListAsync(cancellationToken));

        data.Activity.AddRange(await _context.Set<AuditLog>()
            .Where(a => a.UserId == id)
            .OrderBy(a => a.Id)
            .Select(a => new ExportedActivity
            {
                CreatedAt = a.CreatedAt,
                Action = a.Action,
                EntityType = a.EntityType,
                EntityId = a.EntityId,
                IpAddress = a.IpAddress,
                UserAgent = a.UserAgent
            })
            .ToListAsync(cancellationToken));
    }
}
