using FluentAssertions;
using GeneralWebApi.Domain.Entities.Permissions;
using GeneralWebApi.Integration.Context;
using GeneralWebApi.Integration.Seeds;
using Microsoft.EntityFrameworkCore;

namespace GeneralWebApi.UnitTests.Services;

public sealed class PermissionSeedDataTests : IDisposable
{
    private readonly ApplicationDbContext _context = new(new DbContextOptionsBuilder<ApplicationDbContext>()
        .UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);

    public void Dispose() => _context.Dispose();

    [Fact]
    public async Task Seed_AddsOnlyMissingPermissions()
    {
        // Same name as one initial permission, same resource + action as another
        _context.Permissions.AddRange(
            new Permission { Name = "employee.create", Resource = "Custom", Action = "Custom" },
            new Permission { Name = "Custom", Resource = "Employee", Action = "Read" });
        await _context.SaveChangesAsync();

        await PermissionSeedData.SeedAsync(_context);
        await PermissionSeedData.SeedAsync(_context);

        var permissions = await _context.Permissions.ToListAsync();
        permissions.Should().HaveCount(PermissionSeedData.GetInitialPermissions().Count);
        permissions.Select(p => p.Name).Should().Contain("Employee.Update")
            .And.NotContain(["Employee.Create", "Employee.Read"]);
        permissions.Where(p => p.CreatedBy == "System").Should().OnlyContain(p => p.CreatedAt > DateTime.UtcNow.AddMinutes(-1));
    }
}
