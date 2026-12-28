using System;
using System.Linq;
using System.Threading.Tasks;
using AutoMapper;
using GeneralWebApi.Application.Configuration;
using GeneralWebApi.Application.Mappings;
using GeneralWebApi.Application.Services;
using GeneralWebApi.Domain.Entities.Anagraphy;
using GeneralWebApi.Domain.Entities.Documents;
using GeneralWebApi.Domain.Entities.Documents.Approvals;
using GeneralWebApi.DTOs.Contract;
using GeneralWebApi.Integration.Context;
using GeneralWebApi.Integration.Repository.Base;
using GeneralWebApi.Integration.Repository.DocumentsRepository;
using GeneralWebApi.Integration.Repository.DocumentsRepository.Approvals;
using GeneralWebApi.Integration.Repository.SettingsRepository;
using GeneralWebApi.IntegrationTests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Xunit;

namespace GeneralWebApi.IntegrationTests;

[Collection("Testcontainers")]
public class ContractTermsTestContainerTests
{
    private readonly DbContextOptions<ApplicationDbContext> _options;

    public ContractTermsTestContainerTests(SqlServerTestcontainerFixture dbFixture)
    {
        _options = new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseSqlServer(dbFixture.ConnectionString)
            .Options;
    }

    // Make sure the docker desktop is running

    [Fact]
    public async Task New_Contract_Should_Be_Compared_With_The_Others_And_Keep_Its_Terms()
    {
        var employeeId = await AddEmployeeAsync(1);
        await using var db = new ApplicationDbContext(_options);
        await Service(db).CreateAsync(New(employeeId, new(2025, 1, 1), new(2025, 10, 31)));

        var second = New(employeeId, new(2025, 12, 1), new(2026, 5, 31));
        await Assert.ThrowsAsync<InvalidOperationException>(() => Service(db).CreateAsync(second));

        second.FixedTermReason = FixedTermReasons.Replacement;
        second.FixedTermReasonDetails = "Parental leave";
        second.CollectiveAgreement = "Commercio";
        var saved = await Service(db).CreateAsync(second);

        await using var other = new ApplicationDbContext(_options);
        var stored = await other.Contracts.SingleAsync(c => c.Id == saved.Id);
        Assert.Equal(("Replacement", "Parental leave", "Commercio", "4"),
            (stored.FixedTermReason, stored.FixedTermReasonDetails, stored.CollectiveAgreement, stored.JobLevel));

        // A deleted contract does not count any more
        await Contracts(db).DeleteAsync((await db.Contracts.FirstAsync(c => c.EmployeeId == employeeId)).Id);
        var third = Check(employeeId, new(2026, 7, 1), new(2026, 12, 31));
        Assert.Empty(await Service(db).CheckTermsAsync(third));
    }

    [Fact]
    public async Task Renewal_Should_Be_Checked_Without_Saving_It()
    {
        var employeeId = await AddEmployeeAsync(2);
        await using var db = new ApplicationDbContext(_options);
        var today = DateTime.Today;
        var id = (await Service(db).CreateAsync(New(employeeId, today.AddMonths(-6), today.AddDays(-1)))).Id;

        Assert.Empty(await Service(db).CheckTermsAsync(id, renewed: false));
        Assert.Equal(["reasonMissing", "alreadyEnded"], (await Service(db).CheckTermsAsync(id, renewed: true)).Select(i => i.Code));
        await Assert.ThrowsAsync<InvalidOperationException>(() => Service(db).RenewAsync(id));

        await using var other = new ApplicationDbContext(_options);
        await other.SaveChangesAsync();
        var stored = await other.Contracts.SingleAsync(c => c.Id == id);
        Assert.Equal((today.AddDays(-1), 0), (stored.EndDate, stored.ExtensionCount));
    }

    [Fact]
    public async Task Saved_Terms_Should_Not_Be_Checked_Again()
    {
        var employeeId = await AddEmployeeAsync(3);
        await using var db = new ApplicationDbContext(_options);
        // From before the rules: longer than 12 months without a reason
        var old = await Contracts(db).AddAsync(new Contract
        {
            EmployeeId = employeeId, ContractType = "Fixed", StartDate = new(2024, 1, 1), EndDate = new(2025, 6, 30), Status = "Expired", JobLevel = "4",
        });

        var terms = Check(employeeId, old.StartDate, old.EndDate!.Value);
        terms.Id = old.Id;
        Assert.Empty(await Service(db).CheckTermsAsync(terms));
        terms.EndDate = new(2025, 7, 31);
        Assert.Equal("reasonMissing", Assert.Single(await Service(db).CheckTermsAsync(terms)).Code);
        Assert.Equal("reasonMissing", Assert.Single(await Service(db).CheckTermsAsync(old.Id, renewed: false)).Code);
    }

    private async Task<int> AddEmployeeAsync(int number)
    {
        await using var db = new ApplicationDbContext(_options);
        var employee = new Employee
        {
            FirstName = "Terms",
            LastName = "Test",
            EmployeeNumber = $"EMPTERMS{number}",
            Email = $"terms{number}.test@example.com",
            TaxCode = $"TERMSTEST000000{number}",
            HireDate = DateTime.UtcNow,
            IsActive = true,
        };
        db.Add(employee);
        await db.SaveChangesAsync();
        return employee.Id;
    }

    private static CreateContractDto New(int employeeId, DateTime start, DateTime end) => new()
    {
        EmployeeId = employeeId, ContractType = "Fixed", StartDate = start, EndDate = end, Status = "Active", JobLevel = "4", Notes = ""
    };

    private static ContractTermsDto Check(int employeeId, DateTime start, DateTime end) => new()
    {
        EmployeeId = employeeId, ContractType = "Fixed", StartDate = start, EndDate = end, JobLevel = "4"
    };

    private static ContractRepository Contracts(ApplicationDbContext db) => new(db, NullLogger<BaseRepository<Contract>>.Instance);

    private static ContractService Service(ApplicationDbContext db) => new(
        Contracts(db),
        new ContractApprovalRepository(db, NullLogger<BaseRepository<ContractApproval>>.Instance),
        new CompanySettingsService(new CompanySettingsRepository(db), Options.Create(new LeaveSettings()), Options.Create(new DataRetentionSettings()),
            NullLogger<CompanySettingsService>.Instance),
        NullLogger<ContractService>.Instance,
        new MapperConfiguration(c => c.AddProfile<ContractMappingProfile>(), NullLoggerFactory.Instance).CreateMapper());
}
