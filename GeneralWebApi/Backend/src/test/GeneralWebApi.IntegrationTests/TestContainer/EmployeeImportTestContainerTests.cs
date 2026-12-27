using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using AutoMapper;
using ClosedXML.Excel;
using FluentAssertions;
using GeneralWebApi.Application.Features.Employees.Validators;
using GeneralWebApi.Application.Mappings;
using GeneralWebApi.Application.Services;
using GeneralWebApi.Caching.Services;
using GeneralWebApi.Domain.Entities.Anagraphy;
using GeneralWebApi.DTOs.Employee;
using GeneralWebApi.Integration.Context;
using GeneralWebApi.Integration.Repository.AnagraphyRepository;
using GeneralWebApi.IntegrationTests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using Xunit;

namespace GeneralWebApi.IntegrationTests;

[Collection("Testcontainers")]
public sealed class EmployeeImportTestContainerTests
{
    private readonly DbContextOptions<ApplicationDbContext> _options;
    private readonly string _key = Guid.NewGuid().ToString("N")[..8].ToUpperInvariant();

    public EmployeeImportTestContainerTests(SqlServerTestcontainerFixture dbFixture)
    {
        _options = new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseSqlServer(dbFixture.ConnectionString, o => o.EnableRetryOnFailure()).Options;
    }

    [Theory]
    [InlineData("en")]
    [InlineData("it")]
    [InlineData("es")]
    [InlineData("zh")]
    [InlineData("xx")]
    public async Task Template_CanBeReadBack(string language)
    {
        using var workbook = new XLWorkbook(new MemoryStream(EmployeeImportFile.CreateTemplate(language)));
        (await PreviewAsync(workbook)).Problem.Should().Be(EmployeeImportProblems.Empty, "the columns are known");
    }

    [Fact]
    public async Task ValidRows_AreImportedTogether()
    {
        var (department, position, boss) = await AddCompanyAsync();
        using var file = Workbook(
            // The manager comes later in the file, and her manager is employed already
            Person(1, manager: $"{_key}2@TEST.local", more: row =>
            {
                row["Dipartimento"] = department.Code;
                row["Posizione"] = position.Title.ToUpperInvariant();
                row["Stipendio"] = 32000.5;
                row["CAP"] = 100;
                row["Telefono"] = "0039 06 1";
            }),
            Person(2, manager: boss.EmployeeNumber, more: row =>
            {
                row["Matricola"] = $"{_key}-2";
                row["Data di assunzione"] = "05/03/2020";
                row["Stipendio"] = "28000,50";
            }));

        var preview = await PreviewAsync(file);
        preview.Problem.Should().BeNull();
        preview.Rows.Should().OnlyContain(r => r.Issues.Count == 0);
        (await CountAsync()).Should().Be(0, "a preview saves nothing");

        var result = await ImportAsync(file, 2, 3);
        result.Imported.Should().Be(2);

        await using var db = new ApplicationDbContext(_options);
        var first = await db.Employees.SingleAsync(e => e.Email == $"{_key}1@test.local");
        var second = await db.Employees.SingleAsync(e => e.Email == $"{_key}2@test.local");
        (first.DepartmentId, first.PositionId, first.ManagerId).Should().Be((department.Id, position.Id, second.Id));
        (first.CurrentSalary, first.SalaryCurrency, first.PostalCode, first.PhoneNumber).Should().Be((32000.5m, "EUR", "00100", "0039 06 1"));
        (first.EmploymentStatus, first.EmploymentType, first.EmployeeNumber.Length).Should().Be(("Active", "FullTime", 11));
        (second.ManagerId, second.IsManager, second.HireDate, second.CurrentSalary).Should().Be((boss.Id, true, new DateTime(2020, 3, 5), 28000.5m));
        (await db.Employees.SingleAsync(e => e.Id == boss.Id)).IsManager.Should().BeTrue();
        // As for an employee added by hand: only who starts now has a checklist
        (await db.Checklists.CountAsync(c => c.EmployeeId == first.Id)).Should().Be(1);
        (await db.Checklists.CountAsync(c => c.EmployeeId == second.Id)).Should().Be(0);

        var again = await PreviewAsync(file);
        again.Rows.Should().OnlyContain(r => r.Issues.Any(i => i.Code == EmployeeImportIssues.AlreadyUsed));
        await FluentActions.Awaiting(() => ImportAsync(file, 2, 3)).Should().ThrowAsync<InvalidOperationException>();
        (await CountAsync()).Should().Be(2);
    }

    [Fact]
    public async Task Mistakes_AreReportedForEachRow()
    {
        var (_, _, boss) = await AddCompanyAsync();
        using var file = Workbook(
            Person(1, more: r => { r["Nome"] = " "; r["E-mail"] = "abc"; r["Codice fiscale"] = new string('A', 17); }),
            Person(2, more: r => { r["Data di assunzione"] = "31/02/2024"; r["Stipendio"] = "30.000"; r["Valuta"] = "€"; }),
            Person(3, more: r => { r["Data di assunzione"] = DateTime.Today.AddYears(2); r["Tipo di impiego"] = "boh"; r["Stipendio"] = -1; }),
            Person(4, more: r => { r["Dipartimento"] = "Nessuno"; r["Posizione"] = "Nessuna"; r["Responsabile (e-mail o numero)"] = "nessuno"; }),
            Person(5, more: r => r["E-mail"] = boss.Email),
            Person(6, more: r => r["Codice fiscale"] = "SAME" + _key),
            Person(7, more: r => r["Codice fiscale"] = "same" + _key),
            Person(8));

        var rows = (await PreviewAsync(file)).Rows;

        rows.Select(r => string.Join(' ', r.Issues.Select(i => $"{i.Field}:{i.Code}").Order(StringComparer.Ordinal))).Should().Equal(
            "email:invalidEmail firstName:required taxCode:tooLong",
            "hireDate:invalidDate salary:invalidNumber salaryCurrency:invalidCurrency",
            "employmentType:unknownOption hireDate:tooFarAhead salary:invalidNumber",
            "department:notFound manager:notFound position:notFound",
            "email:alreadyUsed",
            "taxCode:repeatedInFile",
            "taxCode:repeatedInFile",
            "");
        rows[0].Issues.Single(i => i.Field == "taxCode").Limit.Should().Be(16);
        rows[1].Issues.Single(i => i.Field == "salary").Value.Should().Be("30.000");

        // Only the rows that were shown as valid
        await FluentActions.Awaiting(() => ImportAsync(file, 8, 9)).Should().ThrowAsync<InvalidOperationException>();
        await FluentActions.Awaiting(() => ImportAsync(file)).Should().ThrowAsync<InvalidOperationException>();
        (await ImportAsync(file, 9)).Imported.Should().Be(1);
    }

    [Fact]
    public async Task Managers_InTheFileMustBeValidToo()
    {
        using var file = Workbook(
            Person(1, manager: $"{_key}2@test.local"),
            Person(2, manager: $"{_key}1@test.local"),
            Person(3, manager: $"{_key}1@test.local"),
            Person(4, manager: $"{_key}3@test.local"),
            Person(5, manager: $"{_key}5@test.local"),
            Person(6));

        (await PreviewAsync(file)).Rows.Select(r => r.Issues.SingleOrDefault()?.Code).Should().Equal(
            EmployeeImportIssues.ManagerCircle, EmployeeImportIssues.ManagerCircle,
            EmployeeImportIssues.ManagerHasProblem, EmployeeImportIssues.ManagerHasProblem,
            EmployeeImportIssues.ManagerCircle, null);
    }

    [Fact]
    public async Task SameTitleInTwoDepartments_IsFoundThroughTheDepartment()
    {
        var (department, position, _) = await AddCompanyAsync();
        await using (var db = new ApplicationDbContext(_options))
        {
            db.Add(new Position
            {
                Title = position.Title, Code = $"{_key}P2",
                Department = new Department { Name = $"Other {_key}", Code = $"{_key}D2" }
            });
            await db.SaveChangesAsync();
        }
        using var file = Workbook(
            Person(1, more: r => r["Posizione"] = position.Title),
            Person(2, more: r => { r["Posizione"] = position.Title; r["Dipartimento"] = department.Name; }));

        (await PreviewAsync(file)).Rows.Select(r => r.Issues.SingleOrDefault()?.Code)
            .Should().Equal(EmployeeImportIssues.SeveralFound, null);
    }

    [Fact]
    public async Task UnusableFiles_AreExplained()
    {
        await using var db = new ApplicationDbContext(_options);
        (await Service(db).PreviewAsync(new MemoryStream(Encoding.UTF8.GetBytes("Nome;Cognome")))).Problem
            .Should().Be(EmployeeImportProblems.Unreadable);

        using var other = new XLWorkbook();
        other.AddWorksheet().Cell(1, 1).Value = "Nome";
        var preview = await PreviewAsync(other);
        preview.Problem.Should().Be(EmployeeImportProblems.MissingColumns);
        preview.MissingColumns.Should().Equal("lastName", "email", "taxCode", "hireDate", "employmentType");
    }

    [Fact]
    public async Task LargestFile_IsImported_AndOneRowMoreIsNot()
    {
        using var file = Workbook(Enumerable.Range(1, EmployeeImportFile.MaxRows).Select(i => Person(i)).ToArray());
        (await ImportAsync(file, Enumerable.Range(2, EmployeeImportFile.MaxRows).ToArray())).Imported.Should().Be(1000);
        (await CountAsync()).Should().Be(1000);

        file.Worksheets.First().Cell(EmployeeImportFile.MaxRows + 2, 1).Value = "one more";
        (await PreviewAsync(file)).Problem.Should().Be(EmployeeImportProblems.TooManyRows);
    }

    private Dictionary<string, XLCellValue> Person(int number, string? manager = null, Action<Dictionary<string, XLCellValue>>? more = null)
    {
        var row = new Dictionary<string, XLCellValue>
        {
            ["Nome *"] = "Anna", ["Cognome *"] = _key, ["E-mail"] = $"{_key}{number}@test.local", ["Codice fiscale"] = $"{_key}{number}",
            ["Data di assunzione"] = DateTime.Today, ["Tipo di impiego"] = "Tempo pieno"
        };
        if (manager != null)
            row["Responsabile (e-mail o numero)"] = manager;
        var changes = new Dictionary<string, XLCellValue>();
        more?.Invoke(changes);
        foreach (var (name, value) in changes)
            row[row.ContainsKey(name + " *") ? name + " *" : name] = value;
        return row;
    }

    private static XLWorkbook Workbook(params Dictionary<string, XLCellValue>[] rows)
    {
        var workbook = new XLWorkbook();
        var sheet = workbook.AddWorksheet();
        var names = rows.SelectMany(r => r.Keys).Distinct().ToList();
        for (var column = 0; column < names.Count; column++)
        {
            sheet.Cell(1, column + 1).Value = names[column];
            for (var row = 0; row < rows.Length; row++)
            {
                if (rows[row].TryGetValue(names[column], out var value))
                    sheet.Cell(row + 2, column + 1).Value = value;
            }
        }
        return workbook;
    }

    private async Task<(Department Department, Position Position, Employee Boss)> AddCompanyAsync()
    {
        await using var db = new ApplicationDbContext(_options);
        var department = new Department { Name = $"Vendite {_key}", Code = $"{_key}D1" };
        var position = new Position { Title = $"Venditore {_key}", Code = $"{_key}P1", Department = department };
        var boss = new Employee
        {
            FirstName = "Capo", LastName = "Boss", EmployeeNumber = $"{_key}-B", Email = $"boss{_key}@test.local",
            HireDate = DateTime.Today.AddYears(-5), EmploymentStatus = "Active", EmploymentType = "FullTime"
        };
        db.AddRange(position, boss);
        await db.SaveChangesAsync();
        return (department, position, boss);
    }

    private async Task<int> CountAsync()
    {
        await using var db = new ApplicationDbContext(_options);
        return await db.Employees.CountAsync(e => e.LastName == _key);
    }

    private async Task<EmployeeImportPreviewDto> PreviewAsync(XLWorkbook workbook)
    {
        await using var db = new ApplicationDbContext(_options);
        return await Service(db).PreviewAsync(Save(workbook));
    }

    private async Task<EmployeeImportResultDto> ImportAsync(XLWorkbook workbook, params int[] rows)
    {
        await using var db = new ApplicationDbContext(_options);
        return await Service(db).ImportAsync(Save(workbook), rows);
    }

    private static MemoryStream Save(XLWorkbook workbook)
    {
        var stream = new MemoryStream();
        workbook.SaveAs(stream);
        stream.Position = 0;
        return stream;
    }

    private static EmployeeImportService Service(ApplicationDbContext db) => new(
        new EmployeeRepository(db, NullLogger<EmployeeRepository>.Instance),
        new EmployeeImportRepository(db),
        new CreateEmployeeDtoValidator(),
        new MapperConfiguration(c => c.AddProfile<EmployeeMappingProfile>(), NullLoggerFactory.Instance).CreateMapper(),
        Mock.Of<IRedisCacheService>(),
        NullLogger<EmployeeImportService>.Instance);
}
