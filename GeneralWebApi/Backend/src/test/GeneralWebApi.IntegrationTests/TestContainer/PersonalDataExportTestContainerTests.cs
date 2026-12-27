using System;
using System.Threading.Tasks;
using FluentAssertions;
using GeneralWebApi.Domain.Entities;
using GeneralWebApi.Domain.Entities.Anagraphy;
using GeneralWebApi.Domain.Entities.Documents;
using GeneralWebApi.Domain.Entities.Documents.Approvals;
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
            new ContractFile { Contract = contract, FileName = "a.pdf", FilePath = "x", Size = 1 },
            new User { Name = "export-test", Email = "export@test.local", PasswordHash = "x", Role = "User", Employee = employee });
        await db.SaveChangesAsync();

        var result = await new PersonalDataExportRepository(db).GetAsync(employee.Id);

        result!.Contracts.Should().ContainSingle();
        result.Contracts[0].Files.Should().ContainSingle();
        result.Contracts[0].Approvals.Should().ContainSingle().Which.Steps.Should().ContainSingle();
        result.Accounts.Should().ContainSingle().Which.Username.Should().Be("export-test");
    }
}
