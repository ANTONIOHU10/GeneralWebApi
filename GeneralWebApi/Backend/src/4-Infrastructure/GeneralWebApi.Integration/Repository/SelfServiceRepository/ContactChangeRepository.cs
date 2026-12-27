using GeneralWebApi.Domain.Entities.SelfService;
using GeneralWebApi.DTOs.SelfService;
using GeneralWebApi.Integration.Context;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace GeneralWebApi.Integration.Repository.SelfServiceRepository;

public class ContactChangeRepository : IContactChangeRepository
{
    private const int DuplicateKey = 2601;

    private readonly ApplicationDbContext _context;

    public ContactChangeRepository(ApplicationDbContext context)
    {
        _context = context;
    }

    private IQueryable<ContactChangeRequest> Active => _context.ContactChangeRequests.Where(r => !r.IsDeleted && !r.Employee.IsDeleted);

    public Task<ContactDetailsDto?> GetCurrentAsync(int employeeId, CancellationToken cancellationToken = default) =>
        _context.Employees.Where(e => e.Id == employeeId && !e.IsDeleted)
            .Select(e => new ContactDetailsDto
            {
                PhoneNumber = e.PhoneNumber,
                Address = e.Address,
                City = e.City,
                PostalCode = e.PostalCode,
                Country = e.Country
            })
            .FirstOrDefaultAsync(cancellationToken);

    public Task<List<ContactChangeDto>> GetByEmployeeAsync(int employeeId, CancellationToken cancellationToken = default) =>
        Active.Where(r => r.EmployeeId == employeeId)
            .OrderByDescending(r => r.Id)
            .Select(r => new ContactChangeDto
            {
                Id = r.Id,
                Status = r.Status,
                CreatedAt = r.CreatedAt,
                DecidedAt = r.DecidedAt,
                RejectionReason = r.RejectionReason,
                Requested = new ContactDetailsDto
                {
                    PhoneNumber = r.PhoneNumber,
                    Address = r.Address,
                    City = r.City,
                    PostalCode = r.PostalCode,
                    Country = r.Country
                }
            })
            .ToListAsync(cancellationToken);

    public Task<List<PendingContactChangeDto>> GetPendingAsync(int? exceptEmployeeId, CancellationToken cancellationToken = default) =>
        Active.Where(r => r.Status == ContactChangeStatuses.Pending && (exceptEmployeeId == null || r.EmployeeId != exceptEmployeeId))
            .OrderBy(r => r.Id)
            .Select(r => new PendingContactChangeDto
            {
                Id = r.Id,
                Status = r.Status,
                CreatedAt = r.CreatedAt,
                EmployeeId = r.EmployeeId,
                EmployeeName = r.Employee.FirstName + " " + r.Employee.LastName,
                DepartmentName = r.Employee.Department!.Name,
                Requested = new ContactDetailsDto
                {
                    PhoneNumber = r.PhoneNumber,
                    Address = r.Address,
                    City = r.City,
                    PostalCode = r.PostalCode,
                    Country = r.Country
                },
                Current = new ContactDetailsDto
                {
                    PhoneNumber = r.Employee.PhoneNumber,
                    Address = r.Employee.Address,
                    City = r.Employee.City,
                    PostalCode = r.Employee.PostalCode,
                    Country = r.Employee.Country
                }
            })
            .ToListAsync(cancellationToken);

    public Task<ContactChangeRequest?> FindAsync(int id, CancellationToken cancellationToken = default) =>
        Active.Include(r => r.Employee).FirstOrDefaultAsync(r => r.Id == id, cancellationToken);

    public async Task<bool> TryAddAsync(ContactChangeRequest request, CancellationToken cancellationToken = default)
    {
        request.CreatedAt = DateTime.UtcNow;
        _context.ContactChangeRequests.Add(request);
        try
        {
            await _context.SaveChangesAsync(cancellationToken);
            return true;
        }
        catch (DbUpdateException ex) when (ex.InnerException is SqlException { Number: DuplicateKey })
        {
            return false;
        }
    }

    public async Task<bool> TrySaveAsync(ContactChangeRequest request, CancellationToken cancellationToken = default)
    {
        request.Version++;
        request.UpdatedAt = DateTime.UtcNow;
        try
        {
            await _context.SaveChangesAsync(cancellationToken);
            return true;
        }
        catch (DbUpdateConcurrencyException)
        {
            return false;
        }
    }
}
