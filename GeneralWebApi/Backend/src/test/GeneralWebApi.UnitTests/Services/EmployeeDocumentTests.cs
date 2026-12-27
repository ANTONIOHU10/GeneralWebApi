using AutoMapper;
using FluentAssertions;
using GeneralWebApi.Application.Interfaces;
using GeneralWebApi.Application.Mappings;
using GeneralWebApi.Application.Services;
using GeneralWebApi.Domain.Entities.Anagraphy;
using GeneralWebApi.Domain.Entities.Documents;
using GeneralWebApi.DTOs.Certification;
using GeneralWebApi.DTOs.Education;
using GeneralWebApi.DTOs.IdentityDocument;
using GeneralWebApi.Integration.Context;
using GeneralWebApi.Integration.Repository.DocumentRepository;
using GeneralWebApi.Integration.Repository.DocumentsRepository;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;

namespace GeneralWebApi.UnitTests.Services;

/// <summary>
/// Educations, certifications and identity documents
/// </summary>
public sealed class EmployeeDocumentTests : IDisposable
{
    private static readonly DateTime Day = new(2026, 1, 10);
    private readonly ApplicationDbContext _context;
    private readonly EducationService _educations;
    private readonly CertificationService _certifications;
    private readonly IdentityDocumentService _identityDocuments;

    public EmployeeDocumentTests()
    {
        _context = new ApplicationDbContext(new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);
        var anna = new Employee { Id = 1, FirstName = "Anna", LastName = "Conti" };
        var bruno = new Employee { Id = 2, FirstName = "Bruno", LastName = "Rossi" };
        _context.AddRange(
            new Education { Id = 1, Employee = bruno, Institution = "Polimi", Degree = "Master", FieldOfStudy = "Physics", StartDate = Day },
            new Education { Id = 2, Employee = anna, Institution = "Unito", Degree = "Bachelor", FieldOfStudy = "Law", StartDate = Day },
            new Education { Id = 3, Employee = anna, Institution = "Unito", Degree = "Master", FieldOfStudy = "Law", StartDate = Day },
            new Education { Id = 4, Employee = anna, Institution = "Old", Degree = "Old", IsActive = false, IsDeleted = true },
            new Certification { Id = 1, Employee = bruno, Name = "Azure", IssuingOrganization = "Microsoft", IssueDate = Day, ExpiryDate = Day.AddDays(30) },
            new Certification { Id = 2, Employee = anna, Name = "Scrum", IssuingOrganization = "Alliance", IssueDate = Day, ExpiryDate = Day.AddDays(60) },
            new Certification { Id = 3, Employee = anna, Name = "First aid", IssuingOrganization = "Red Cross", IssueDate = Day },
            new Certification { Id = 4, Employee = anna, Name = "Old", IsActive = false, IsDeleted = true },
            new IdentityDocument { Id = 1, Employee = bruno, DocumentType = "Passport", DocumentNumber = "YA1", IssueDate = Day, ExpirationDate = Day.AddDays(30) },
            new IdentityDocument { Id = 2, Employee = anna, DocumentType = "Passport", DocumentNumber = "YA2", IssueDate = Day, ExpirationDate = Day.AddDays(60) },
            new IdentityDocument { Id = 3, Employee = anna, DocumentType = "Passport", IsActive = false, IsDeleted = true });
        _context.SaveChanges();
        _context.ChangeTracker.Clear();

        var mapper = new MapperConfiguration(cfg =>
        {
            cfg.AddProfile<EducationMappingProfile>();
            cfg.AddProfile<CertificationMappingProfile>();
            cfg.AddProfile<IdentityDocumentMappingProfile>();
        }, NullLoggerFactory.Instance).CreateMapper();
        _educations = new EducationService(
            new EducationRepository(_context, NullLogger<EducationRepository>.Instance), NullLogger<EducationService>.Instance, mapper);
        _certifications = new CertificationService(
            new CertificationRepository(_context, NullLogger<CertificationRepository>.Instance), NullLogger<CertificationService>.Instance, mapper);
        _identityDocuments = new IdentityDocumentService(
            new IdentityDocumentRepository(_context, NullLogger<IdentityDocumentRepository>.Instance), NullLogger<IdentityDocumentService>.Instance, mapper);
    }

    public void Dispose() => _context.Dispose();

    [Fact]
    public async Task Search_FindsTheFullNameOfTheEmployee()
    {
        (await _educations.GetPagedAsync(new EducationSearchDto { SearchTerm = "Anna Conti" })).Items.Select(e => e.Id).Should().BeEquivalentTo([2, 3]);
        (await _certifications.GetPagedAsync(new CertificationSearchDto { SearchTerm = "Anna Conti" })).Items.Select(c => c.Id).Should().BeEquivalentTo([2, 3]);
        (await _identityDocuments.GetPagedAsync(new IdentityDocumentSearchDto { SearchTerm = "Anna Conti" })).Items.Select(d => d.Id).Should().Equal(2);
    }

    [Theory]
    [InlineData(false, "Anna")]
    [InlineData(true, "Bruno")]
    public async Task List_IsSortedByEmployee(bool descending, string first)
    {
        const string column = "employeeName";

        (await _educations.GetPagedAsync(new EducationSearchDto { SortBy = column, SortDescending = descending })).Items[0].EmployeeName.Should().StartWith(first);
        (await _certifications.GetPagedAsync(new CertificationSearchDto { SortBy = column, SortDescending = descending })).Items[0].EmployeeName.Should().StartWith(first);
        (await _identityDocuments.GetPagedAsync(new IdentityDocumentSearchDto { SortBy = column, SortDescending = descending })).Items[0].EmployeeName.Should().StartWith(first);
    }

    [Fact]
    public async Task Certifications_AreFilteredByExpiryDate()
    {
        var result = await _certifications.GetPagedAsync(new CertificationSearchDto { ExpiryDateFrom = Day.AddDays(30), ExpiryDateTo = Day.AddDays(59) });

        result.TotalCount.Should().Be(1);
        result.Items.Single().Name.Should().Be("Azure");
    }

    [Fact]
    public async Task Details_HaveTheEmployeeName()
    {
        (await _educations.GetByIdAsync(1)).EmployeeName.Should().Be("Bruno Rossi");
        (await _certifications.GetByIdAsync(1)).EmployeeName.Should().Be("Bruno Rossi");
        (await _identityDocuments.GetByIdAsync(1)).EmployeeName.Should().Be("Bruno Rossi");
    }

    [Fact]
    public async Task DeletedDocuments_AreNotFound()
    {
        await FluentActions.Awaiting(() => _educations.GetByIdAsync(4)).Should().ThrowAsync<KeyNotFoundException>();
        await FluentActions.Awaiting(() => _educations.DeleteAsync(4)).Should().ThrowAsync<KeyNotFoundException>();
        await FluentActions.Awaiting(() => _certifications.GetByIdAsync(4)).Should().ThrowAsync<KeyNotFoundException>();
        await FluentActions.Awaiting(() => _certifications.UpdateAsync(4, new UpdateCertificationDto { Id = 4 })).Should().ThrowAsync<KeyNotFoundException>();
        await FluentActions.Awaiting(() => _identityDocuments.GetByIdAsync(3)).Should().ThrowAsync<KeyNotFoundException>();
    }

    [Theory]
    [InlineData("Master", false)]   // becomes the same as another one of Anna
    [InlineData("Bachelor", true)]  // keeps its own values
    [InlineData("Doctorate", true)]
    public async Task ChangedEducation_IsNotADuplicate(string degree, bool allowed)
    {
        var update = () => _educations.UpdateAsync(new UpdateEducationDto
        {
            Id = 2, EmployeeId = 1, Institution = "Unito", Degree = degree, FieldOfStudy = "Law", StartDate = Day
        });

        if (allowed)
            (await update()).Degree.Should().Be(degree);
        else
            await update.Should().ThrowAsync<InvalidOperationException>();
    }
}
