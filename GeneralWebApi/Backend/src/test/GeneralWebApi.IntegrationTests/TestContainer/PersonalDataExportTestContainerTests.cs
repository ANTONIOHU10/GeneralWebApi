using System;
using System.Linq;
using System.Threading.Tasks;
using FluentAssertions;
using GeneralWebApi.Domain.Entities;
using GeneralWebApi.Domain.Entities.Anagraphy;
using GeneralWebApi.Domain.Entities.Benefits;
using GeneralWebApi.Domain.Entities.Projects;
using GeneralWebApi.Domain.Entities.Documents;
using GeneralWebApi.Domain.Entities.Documents.Approvals;
using GeneralWebApi.DTOs.Employee;
using GeneralWebApi.Integration.Context;
using GeneralWebApi.Integration.Repository.AnagraphyRepository;
using GeneralWebApi.IntegrationTests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace GeneralWebApi.IntegrationTests;

[Collection("Testcontainers")]
public class PersonalDataExportTestContainerTests
{
    private readonly SqlServerTestcontainerFixture _dbFixture;

    public PersonalDataExportTestContainerTests(SqlServerTestcontainerFixture dbFixture)
    {
        _dbFixture = dbFixture;
    }

    // The in-memory database runs queries that SQL Server cannot
    [Fact]
    public async Task All_Queries_Run_On_Sql_Server()
    {
        await using var db = new ApplicationDbContext(new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseSqlServer(_dbFixture.ConnectionString)
            .Options);
        await using var transaction = await db.Database.BeginTransactionAsync(); // rolled back at the end

        var employee = new Employee { FirstName = "Export", LastName = "Test", EmployeeNumber = "EXPORT1", Email = "export@test.local", TaxCode = "EXPORT1", HireDate = new DateTime(2025, 1, 1) };
        var contract = new Contract { Employee = employee, ContractType = "Indefinite", StartDate = new DateTime(2025, 1, 1) };
        db.AddRange(
            contract,
            new ContractApproval { Contract = contract, RequestedBy = "1", ApprovalSteps = [new() { StepOrder = 1, StepName = "HR", ApproverRole = "Admin" }] },
            new EmployeeBenefit { Employee = employee, BenefitTypeId = 4, Amount = 8, Quantity = 20, Currency = "EUR", StartDate = new DateOnly(2026, 1, 1) },
            new ProjectAssignment
            {
                Employee = employee, Percent = 40, StartDate = new(2026, 1, 1), EndDate = new(2026, 2, 1),
                Project = new Project { Name = "Export test", StartDate = new(2026, 1, 1), EndDate = new(2026, 2, 1), Budget = 1, Currency = "EUR" }
            },
            new ContractFile { Contract = contract, FileName = "a.pdf", FilePath = "x", Size = 1 },
            new User { Name = "export-test", Email = "export@test.local", PasswordHash = "x", Role = "User", Employee = employee });
        await db.SaveChangesAsync();
        db.Add(new UserTwoFactor { UserId = db.Users.Single(u => u.Name == "export-test").Id, Secret = "s", EnabledAt = new DateTime(2026, 1, 2) });
        await db.SaveChangesAsync();

        var result = await new PersonalDataExportRepository(db).GetAsync(employee.Id);

        result!.Contracts.Should().ContainSingle();
        result.Contracts[0].Files.Should().ContainSingle();
        result.Contracts[0].Approvals.Should().ContainSingle().Which.Steps.Should().ContainSingle();
        result.Projects.Should().ContainSingle().Which.Name.Should().Be("Export test");
        result.Benefits.Should().ContainSingle().Which.Name.Should().Be("Meal vouchers");
        result.Accounts.Should().ContainSingle().Which.Should().Match<ExportedAccount>(a =>
            a.Username == "export-test" && a.TwoFactorEnabledAt == new DateTime(2026, 1, 2));
    }
}
