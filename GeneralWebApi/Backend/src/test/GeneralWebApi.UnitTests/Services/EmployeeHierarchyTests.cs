using FluentAssertions;
using GeneralWebApi.Domain.Entities.Anagraphy;
using GeneralWebApi.Integration.Context;
using GeneralWebApi.Integration.Repository.AnagraphyRepository;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;

namespace GeneralWebApi.UnitTests.Services;

public sealed class EmployeeHierarchyTests : IDisposable
{
    private readonly ApplicationDbContext _context;
    private readonly EmployeeRepository _sut;

    public EmployeeHierarchyTests()
    {
        _context = new ApplicationDbContext(new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);
        // 1 > 2 > 3 > (4, 5) > ... and people who must not appear
        _context.AddRange(
            Create(1, null), Create(2, 1), Create(3, 2),
            Create(5, 3, "B"), Create(4, 3, "A"), Create(6, 3, status: "Terminated"), Create(7, 3, deleted: true),
            Create(8, 4), Create(9, 4), Create(10, 4, status: "OnLeave"),
            Create(20, 21), Create(21, 20), Create(30, 7), Create(40, null));
        _context.SaveChanges();
        _sut = new EmployeeRepository(_context, NullLogger<EmployeeRepository>.Instance);
    }

    public void Dispose() => _context.Dispose();

    [Fact]
    public async Task Hierarchy_HasTwoManagersTheTeamAndTheDirectReports()
    {
        var result = (await _sut.GetHierarchyAsync(4))!;

        result.TopManagerId.Should().Be(1);
        result.Manager!.Id.Should().Be(3);
        result.Manager.Manager!.Id.Should().Be(2);
        result.Manager.Manager.Manager.Should().BeNull();
        result.Manager.Subordinates.Select(e => e.Id).Should().Equal(4, 5);
        result.Manager.DirectReportCount.Should().Be(2);
        result.Subordinates.Select(e => e.Id).Should().Equal(8, 9);
        result.DirectReportCount.Should().Be(2);
    }

    [Fact]
    public async Task InactiveEmployee_IsStillPartOfTheTeam()
    {
        (await _sut.GetHierarchyAsync(10))!.Manager!.Subordinates.Select(e => e.Id).Should().Equal(8, 9, 10);
    }

    [Theory]
    [InlineData(40)] // no manager
    [InlineData(30)] // the manager is deleted
    public async Task WithoutManager_HasNoTop(int id)
    {
        var result = (await _sut.GetHierarchyAsync(id))!;

        result.Manager.Should().BeNull();
        result.TopManagerId.Should().BeNull();
        result.Subordinates.Should().BeEmpty();
    }

    [Fact]
    public async Task ManagersInACircle_DoNotLoop()
    {
        (await _sut.GetHierarchyAsync(20))!.TopManagerId.Should().Be(21);
    }

    [Theory]
    [InlineData(7)]
    [InlineData(999)]
    public async Task DeletedOrMissingEmployee_IsNotFound(int id)
    {
        (await _sut.GetHierarchyAsync(id)).Should().BeNull();
    }

    private static Employee Create(int id, int? managerId, string name = "X", string status = "Active", bool deleted = false) => new()
    {
        Id = id,
        ManagerId = managerId,
        FirstName = name,
        LastName = name,
        EmployeeNumber = $"E{id}",
        Email = $"e{id}@example.com",
        EmploymentStatus = status,
        IsActive = true,
        IsDeleted = deleted
    };
}
