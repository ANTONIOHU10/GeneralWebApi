using System;
using System.Linq;
using System.Threading.Tasks;
using GeneralWebApi.Domain.Entities.Anagraphy;
using GeneralWebApi.Domain.Entities.Leave;
using GeneralWebApi.Integration.Context;
using GeneralWebApi.Integration.Repository.Base;
using GeneralWebApi.Integration.Repository.LeaveRepository;
using GeneralWebApi.IntegrationTests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace GeneralWebApi.IntegrationTests;

[Collection("Testcontainers")]
public class LeaveRequestTestContainerTests
{
    private readonly DbContextOptions<ApplicationDbContext> _options;

    public LeaveRequestTestContainerTests(SqlServerTestcontainerFixture dbFixture)
    {
        _options = new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseSqlServer(dbFixture.ConnectionString)
            .Options;
    }

    // Make sure the docker desktop is running

    [Fact]
    public async Task Two_Decisions_At_The_Same_Time_Should_Save_Only_The_First()
    {
        await using var first = new ApplicationDbContext(_options);
        await using var second = new ApplicationDbContext(_options);
        var (firstRepository, secondRepository) = (CreateRepository(first), CreateRepository(second));

        var id = (await firstRepository.AddAsync(new LeaveRequest
        {
            Employee = new Employee
            {
                FirstName = "Leave",
                LastName = "Test",
                EmployeeNumber = "EMPLEAVE1",
                Email = "leave.test@example.com",
                TaxCode = "LEAVETEST0000001",
                HireDate = DateTime.UtcNow,
                IsActive = true,
            },
            StartDate = new DateOnly(2027, 3, 1),
            EndDate = new DateOnly(2027, 3, 5),
            WorkingDays = 5,
        })).Id;

        // both read the request while it is pending
        var approved = (await firstRepository.GetWithEmployeeAsync(id))!;
        var rejected = (await secondRepository.GetWithEmployeeAsync(id))!;
        approved.Status = LeaveStatuses.Approved;
        rejected.Status = LeaveStatuses.Rejected;

        await firstRepository.UpdateAsync(approved);
        await Assert.ThrowsAsync<DbUpdateConcurrencyException>(() => secondRepository.UpdateAsync(rejected));

        await using var db = new ApplicationDbContext(_options);
        var repository = CreateRepository(db);
        var saved = Assert.Single(await repository.GetByEmployeeIdAsync(approved.EmployeeId));
        Assert.Equal(LeaveStatuses.Approved, saved.Status);
        Assert.Equal(new DateOnly(2027, 3, 5), saved.EndDate);

        // the last day is taken, the next one is free
        Assert.True(await repository.HasOverlapAsync(approved.EmployeeId, saved.EndDate, saved.EndDate.AddDays(3)));
        Assert.False(await repository.HasOverlapAsync(approved.EmployeeId, saved.EndDate.AddDays(1), saved.EndDate.AddDays(3)));
        Assert.DoesNotContain(await repository.GetPendingAsync(null, null), r => r.Id == id);
    }

    private static LeaveRequestRepository CreateRepository(ApplicationDbContext db) =>
        new(db, NullLogger<BaseRepository<LeaveRequest>>.Instance);
}
