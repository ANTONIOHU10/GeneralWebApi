using FluentAssertions;
using GeneralWebApi.Domain.Entities.Base;
using GeneralWebApi.Domain.Entities.Permissions;
using GeneralWebApi.Integration.Context;
using GeneralWebApi.Integration.Repository.BasesRepository;
using Microsoft.EntityFrameworkCore;

namespace GeneralWebApi.UnitTests.Services;

/// <summary>
/// These repositories do not inherit BaseRepository, so they must set the audit dates themselves
/// </summary>
public sealed class PermissionAuditFieldsTests : IDisposable
{
    private readonly ApplicationDbContext _context = new(new DbContextOptionsBuilder<ApplicationDbContext>()
        .UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);

    public void Dispose() => _context.Dispose();

    [Fact]
    public async Task Create_SetsCreationDate()
    {
        var role = await new RoleRepository(_context).CreateAsync(new Role { Name = "HR" });
        var permission = await new PermissionRepository(_context).CreateAsync(new Permission { Name = "Employee.Read" });

        BaseEntity[] created =
        [
            role,
            permission,
            await new RolePermissionRepository(_context).CreateAsync(
                new RolePermission { RoleId = role.Id, PermissionId = permission.Id }),
            await new EmployeeRoleRepository(_context).CreateAsync(new EmployeeRole { RoleId = role.Id, EmployeeId = 1 })
        ];

        created.Should().AllSatisfy(e => e.CreatedAt.Should().BeCloseTo(DateTime.UtcNow, TimeSpan.FromMinutes(1)));
    }

    [Fact]
    public async Task Update_ChangesOnlyUpdateDate()
    {
        var repository = new RoleRepository(_context);
        var role = await repository.CreateAsync(new Role { Name = "HR" });
        var createdAt = role.CreatedAt;
        role.UpdatedAt = null;

        await repository.UpdateAsync(role);

        role.CreatedAt.Should().Be(createdAt);
        role.UpdatedAt.Should().NotBeNull();
    }
}
