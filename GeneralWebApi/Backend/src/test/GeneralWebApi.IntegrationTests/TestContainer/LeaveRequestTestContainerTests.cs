using System;
using System.Linq;
using System.Threading.Tasks;
using GeneralWebApi.Domain.Entities.Anagraphy;
using GeneralWebApi.Domain.Entities.Leave;
using GeneralWebApi.Domain.Entities.Messaging;
using GeneralWebApi.Integration.Context;
using GeneralWebApi.Integration.Repository.Base;
using GeneralWebApi.Integration.Repository.LeaveRepository;
using GeneralWebApi.Integration.Repository.OutboxRepository;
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
        Assert.DoesNotContain((await repository.GetPendingAsync(new() { SearchTerm = "Leave Test" }, null, null)).Items, r => r.Id == id);

        // half a day is stored as such and leaves the other half free
        var day = new DateOnly(2027, 3, 10);
        await repository.AddAsync(new LeaveRequest { EmployeeId = approved.EmployeeId, StartDate = day, EndDate = day, DayPart = DayParts.Morning, WorkingDays = 0.5m });
        Assert.Equal(0.5m, await repository.GetPendingAnnualDaysAsync(approved.EmployeeId, 2027));
        Assert.True(await repository.HasOverlapAsync(approved.EmployeeId, day, day));
        Assert.True(await repository.HasOverlapAsync(approved.EmployeeId, day, day, DayParts.Morning));
        Assert.False(await repository.HasOverlapAsync(approved.EmployeeId, day, day, DayParts.Afternoon));
    }

    [Fact]
    public async Task Balance_Is_Saved_With_The_Request_Or_Not_At_All()
    {
        int employeeId, firstId, secondId, thirdId;
        await using (var db = new ApplicationDbContext(_options))
        {
            var employee = new Employee
            {
                FirstName = "Balance",
                LastName = "Test",
                EmployeeNumber = "EMPLEAVE2",
                Email = "balance.test@example.com",
                TaxCode = "LEAVETEST0000002",
                HireDate = DateTime.UtcNow,
                IsActive = true,
            };
            var requests = Enumerable.Range(1, 3).Select(week => new LeaveRequest
            {
                Employee = employee,
                StartDate = new DateOnly(2027, 5, 3).AddDays(7 * week),
                EndDate = new DateOnly(2027, 5, 4).AddDays(7 * week),
                WorkingDays = 2,
            }).ToList();
            await CreateRepository(db).AddRangeAsync(requests);
            (employeeId, firstId, secondId, thirdId) = (employee.Id, requests[0].Id, requests[1].Id, requests[2].Id);
        }

        // two requests of the same employee are approved at the same time, before the balance exists (unique index)
        await ApproveTogetherAsync(firstId, secondId, usedDays: 2);
        // and again when it exists (version)
        await ApproveTogetherAsync(secondId, thirdId, usedDays: 4);

        async Task ApproveTogetherAsync(int savedId, int refusedId, int usedDays)
        {
            await using var first = new ApplicationDbContext(_options);
            await using var second = new ApplicationDbContext(_options);
            var saved = await PrepareAsync(first, savedId);
            var refused = await PrepareAsync(second, refusedId);

            await CreateRepository(first).UpdateAsync(saved);
            var error = await Assert.ThrowsAnyAsync<DbUpdateException>(() => CreateRepository(second).UpdateAsync(refused));
            Assert.Contains(error.Entries, e => e.Entity is LeaveBalance); // what LeaveService looks for

            await using var db = new ApplicationDbContext(_options);
            Assert.Equal(usedDays, (await db.LeaveBalances.SingleAsync(b => b.EmployeeId == employeeId)).UsedDays);
            // the approval that failed left no email behind
            var emails = await db.OutboxMessages.Select(m => m.Payload).ToListAsync();
            Assert.Contains($"{{\"RequestId\":{savedId}}}", emails);
            Assert.DoesNotContain($"{{\"RequestId\":{refusedId}}}", emails);
            Assert.Equal(LeaveStatuses.Pending, (await db.LeaveRequests.SingleAsync(r => r.Id == refusedId)).Status);
        }

        async Task<LeaveRequest> PrepareAsync(ApplicationDbContext db, int id)
        {
            var balances = new LeaveBalanceRepository(db, NullLogger<BaseRepository<LeaveBalance>>.Instance);
            balances.ChangeUsedDays(await balances.GetOrCreateAsync(employeeId, 2027, 20), 2);
            var request = (await CreateRepository(db).GetWithEmployeeAsync(id))!;
            request.Status = LeaveStatuses.Approved;
            new OutboxRepository(db, NullLogger<BaseRepository<OutboxMessage>>.Instance).Enqueue(new { RequestId = id });
            return request;
        }
    }

    [Fact]
    public async Task Only_One_Of_Many_Copies_May_Send_The_Email()
    {
        for (var round = 0; round < 5; round++)
        {
            var key = $"outbox:test-{round}";
            var claims = await Task.WhenAll(Enumerable.Range(0, 8).Select(async _ =>
            {
                await using var db = new ApplicationDbContext(_options);
                return await new EmailDeliveryRepository(db, NullLogger<BaseRepository<EmailDelivery>>.Instance).TryClaimAsync(key);
            }));
            Assert.Single(claims, claim => claim != null);
        }
    }

    private static LeaveRequestRepository CreateRepository(ApplicationDbContext db) =>
        new(db, NullLogger<BaseRepository<LeaveRequest>>.Instance);
}
