using GeneralWebApi.Integration.Context;
using Microsoft.EntityFrameworkCore;

namespace GeneralWebApi.Integration.Repository.AnagraphyRepository;

public class EmployeeImportRepository : IEmployeeImportRepository
{
    private readonly ApplicationDbContext _context;

    public EmployeeImportRepository(ApplicationDbContext context)
    {
        _context = context;
    }

    public async Task<ImportTaken> FindTakenAsync(List<string> numbers, List<string> emails, List<string> taxCodes, CancellationToken cancellationToken = default)
    {
        // Numbers and tax codes are unique in the database, also among deleted employees
        return new ImportTaken(
            numbers.Count == 0 ? [] : await _context.Employees.Where(e => numbers.Contains(e.EmployeeNumber))
                .Select(e => e.EmployeeNumber).ToListAsync(cancellationToken),
            emails.Count == 0 ? [] : await _context.Employees.Where(e => !e.IsDeleted && e.IsActive && emails.Contains(e.Email))
                .Select(e => e.Email).Distinct().ToListAsync(cancellationToken),
            taxCodes.Count == 0 ? [] : await _context.Employees.Where(e => e.TaxCode != "" && taxCodes.Contains(e.TaxCode))
                .Select(e => e.TaxCode).ToListAsync(cancellationToken));
    }

    public async Task<List<ImportJob>> FindDepartmentsAsync(List<string> texts, CancellationToken cancellationToken = default) =>
        texts.Count == 0 ? [] : await _context.Departments
            .Where(d => !d.IsDeleted && d.IsActive && (texts.Contains(d.Name) || texts.Contains(d.Code)))
            .Select(d => new ImportJob(d.Id, d.Code, d.Name, null))
            .ToListAsync(cancellationToken);

    public async Task<List<ImportJob>> FindPositionsAsync(List<string> texts, CancellationToken cancellationToken = default) =>
        texts.Count == 0 ? [] : await _context.Positions
            .Where(p => !p.IsDeleted && p.IsActive && (texts.Contains(p.Title) || texts.Contains(p.Code)))
            .Select(p => new ImportJob(p.Id, p.Code, p.Title, p.DepartmentId))
            .ToListAsync(cancellationToken);

    public async Task<List<ImportManager>> FindManagersAsync(List<string> texts, CancellationToken cancellationToken = default)
    {
        if (texts.Count == 0)
            return [];
        // Two queries, so that each can use its index
        var current = _context.Employees.Where(e => !e.IsDeleted && e.IsActive && e.EmploymentStatus != "Terminated");
        var byEmail = await current.Where(e => texts.Contains(e.Email))
            .Select(e => new ImportManager(e.Id, e.Email, e.EmployeeNumber)).ToListAsync(cancellationToken);
        var byNumber = await current.Where(e => texts.Contains(e.EmployeeNumber))
            .Select(e => new ImportManager(e.Id, e.Email, e.EmployeeNumber)).ToListAsync(cancellationToken);
        return byEmail.Union(byNumber).ToList();
    }
}
