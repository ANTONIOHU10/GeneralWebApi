using GeneralWebApi.Domain.Entities;
using GeneralWebApi.Domain.Entities.Onboarding;
using GeneralWebApi.DTOs.Onboarding;
using GeneralWebApi.Integration.Context;
using Microsoft.EntityFrameworkCore;

namespace GeneralWebApi.Integration.Repository.OnboardingRepository;

public class ChecklistRepository : IChecklistRepository
{
    private readonly ApplicationDbContext _context;

    public ChecklistRepository(ApplicationDbContext context)
    {
        _context = context;
    }

    private IQueryable<Checklist> Active => _context.Checklists.Where(c => !c.IsDeleted && !c.Employee.IsDeleted);

    public async Task<PagedResult<ChecklistDto>> SearchAsync(ChecklistSearchDto search, int? managerId, CancellationToken cancellationToken = default)
    {
        var query = Active.Where(c => c.Items.Any(i => !i.IsDeleted && i.CompletedAt == null) != search.Completed);
        if (managerId != null)
            query = query.Where(c => c.Employee.ManagerId == managerId);
        if (search.EmployeeId != null)
            query = query.Where(c => c.EmployeeId == search.EmployeeId);
        if (!string.IsNullOrWhiteSpace(search.SearchTerm))
        {
            var name = search.SearchTerm.Trim();
            query = query.Where(c => (c.Employee.FirstName + " " + c.Employee.LastName).Contains(name));
        }

        var totalCount = await query.CountAsync(cancellationToken);
        // The most urgent first, but of the finished ones the latest
        var ordered = search.Completed
            ? query.OrderByDescending(c => c.ReferenceDate).ThenByDescending(c => c.Id)
            : query.OrderBy(c => c.Items.Where(i => !i.IsDeleted && i.CompletedAt == null).Min(i => i.DueDate)).ThenBy(c => c.Id);
        var items = await ordered
            .Skip((search.PageNumber - 1) * search.PageSize)
            .Take(search.PageSize)
            .Select(c => new ChecklistDto
            {
                Id = c.Id,
                EmployeeId = c.EmployeeId,
                EmployeeName = c.Employee.FirstName + " " + c.Employee.LastName,
                DepartmentName = c.Employee.Department!.Name,
                Kind = c.Kind,
                ReferenceDate = c.ReferenceDate,
                Items = c.Items.Where(i => !i.IsDeleted).OrderBy(i => i.DueDate).ThenBy(i => i.SortOrder).ThenBy(i => i.Id)
                    .Select(i => new ChecklistItemDto
                    {
                        Id = i.Id,
                        Key = i.Key,
                        Title = i.Title,
                        Responsible = i.Responsible,
                        DueDate = i.DueDate,
                        CompletedAt = i.CompletedAt,
                        CompletedBy = _context.Users.Where(u => u.Id == i.CompletedByUserId).Select(u => u.Name).FirstOrDefault()
                    }).ToList()
            })
            .ToListAsync(cancellationToken);
        return new PagedResult<ChecklistDto>(items, totalCount, search.PageNumber, search.PageSize);
    }

    public Task<Checklist?> FindAsync(int id, CancellationToken cancellationToken = default) =>
        Active.Include(c => c.Employee).Include(c => c.Items.Where(i => !i.IsDeleted)).FirstOrDefaultAsync(c => c.Id == id, cancellationToken);

    public Task<bool> HasOpenAsync(int employeeId, string kind, CancellationToken cancellationToken = default) =>
        Active.AnyAsync(c => c.EmployeeId == employeeId && c.Kind == kind && c.Items.Any(i => !i.IsDeleted && i.CompletedAt == null), cancellationToken);

    public async Task AddAsync(Checklist checklist, CancellationToken cancellationToken = default)
    {
        _context.Checklists.Add(checklist);
        await _context.SaveChangesAsync(cancellationToken);
    }

    public Task SaveAsync(CancellationToken cancellationToken = default) => _context.SaveChangesAsync(cancellationToken);

    public Task<List<ChecklistItem>> GetReminderDueAsync(DateOnly until, CancellationToken cancellationToken = default) =>
        _context.ChecklistItems.AsNoTracking()
            .Where(i => !i.IsDeleted && i.CompletedAt == null && i.RemindedAt == null && i.DueDate <= until
                && !i.Checklist.IsDeleted && !i.Checklist.Employee.IsDeleted)
            .Include(i => i.Checklist).ThenInclude(c => c.Employee)
            .ToListAsync(cancellationToken);

    public async Task<bool> MarkRemindedAsync(IReadOnlyCollection<int> itemIds, CancellationToken cancellationToken = default) =>
        await _context.ChecklistItems.Where(i => itemIds.Contains(i.Id) && i.RemindedAt == null)
            .ExecuteUpdateAsync(s => s.SetProperty(i => i.RemindedAt, DateTime.UtcNow), cancellationToken) > 0;
}
