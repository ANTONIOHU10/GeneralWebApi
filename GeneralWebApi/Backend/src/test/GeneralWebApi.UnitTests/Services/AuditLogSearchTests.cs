using FluentAssertions;
using GeneralWebApi.Domain.Entities.Audit;
using GeneralWebApi.DTOs.Audit;
using GeneralWebApi.Integration.Context;
using GeneralWebApi.Integration.Repository.AuditRepository;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;

namespace GeneralWebApi.UnitTests.Services;

public sealed class AuditLogSearchTests : IDisposable
{
    private readonly ApplicationDbContext _context;
    private readonly AuditLogRepository _sut;

    public AuditLogSearchTests()
    {
        _context = new ApplicationDbContext(new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);
        _context.AddRange(
            new AuditLog { Id = 1, UserName = "admin", Details = "HTTP PUT /api/v1/contracts/12 - Status: 200", EntityId = "12", Category = "Contracts" },
            new AuditLog { Id = 2, UserName = "manager", EntityId = "120", Category = "Contracts" },
            new AuditLog { Id = 3, UserName = "admin", EntityId = "5", Category = "Employees" });
        _context.SaveChanges();
        _sut = new AuditLogRepository(_context, NullLogger<AuditLogRepository>.Instance);
    }

    public void Dispose() => _context.Dispose();

    [Theory]
    [InlineData("manager", null, new[] { 2 })]
    [InlineData(" /contracts/ ", null, new[] { 1 })]
    [InlineData("12", null, new[] { 1 })]
    [InlineData("admin", "Employees", new[] { 3 })]
    [InlineData("nobody", null, new int[0])]
    public async Task SearchTerm_LooksInUserDescriptionAndId(string term, string? category, int[] expected)
    {
        var (items, total) = await _sut.GetPaginatedAsync(new AuditLogSearchDto { SearchTerm = term, Category = category });

        items.Select(a => a.Id).Should().BeEquivalentTo(expected);
        total.Should().Be(expected.Length);
    }
}
