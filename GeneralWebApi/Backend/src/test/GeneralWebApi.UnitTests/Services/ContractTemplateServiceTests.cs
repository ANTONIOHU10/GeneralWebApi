using AutoMapper;
using FluentAssertions;
using GeneralWebApi.Application.Mappings;
using GeneralWebApi.Application.Services;
using GeneralWebApi.Domain.Entities.Documents;
using GeneralWebApi.DTOs.ContractTemplate;
using GeneralWebApi.Integration.Context;
using GeneralWebApi.Integration.Repository.DocumentsRepository;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;

namespace GeneralWebApi.UnitTests.Services;

public sealed class ContractTemplateServiceTests : IDisposable
{
    private readonly ApplicationDbContext _context;
    private readonly ContractTemplateService _sut;

    public ContractTemplateServiceTests()
    {
        _context = new ApplicationDbContext(new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);
        _context.AddRange(
            new ContractTemplate { Id = 1, Name = "Fixed term", ContractType = "Fixed", TemplateContent = "Text", Version = 3, UsageCount = 7 },
            new ContractTemplate { Id = 2, Name = "Old", ContractType = "Fixed", TemplateContent = "Text", IsActive = false },
            new ContractTemplate { Id = 3, Name = "Deleted", ContractType = "Fixed", TemplateContent = "Text", IsDeleted = true });
        _context.SaveChanges();
        _context.ChangeTracker.Clear();

        _sut = new ContractTemplateService(
            new ContractTemplateRepository(_context, NullLogger<ContractTemplateRepository>.Instance),
            new MapperConfiguration(c => c.AddProfile<ContractTemplateMappingProfile>(), NullLoggerFactory.Instance).CreateMapper(),
            NullLogger<ContractTemplateService>.Instance);
    }

    public void Dispose() => _context.Dispose();

    [Fact]
    public async Task GetPaged_ListsInactiveTemplates_ButNotDeletedOnes()
    {
        (await _sut.GetPagedAsync(new ContractTemplateSearchDto())).Items.Select(t => t.Id)
            .Should().BeEquivalentTo([1, 2]);
        (await _sut.GetPagedAsync(new ContractTemplateSearchDto { IsActive = false })).Items
            .Should().ContainSingle(t => t.Id == 2);
    }

    [Fact]
    public async Task Update_DeactivatesTemplate_AndItCanStillBeOpened()
    {
        await _sut.UpdateAsync(1, Update(isActive: false));

        var template = await _sut.GetByIdAsync(1);
        template.Name.Should().Be("New name");
        template.IsActive.Should().BeFalse();
        template.UsageCount.Should().Be(7);
        template.Version.Should().Be(4, "every change is a new version");
    }

    [Fact]
    public async Task Update_DeletedTemplate_IsNotFound()
    {
        await _sut.Invoking(s => s.UpdateAsync(3, Update())).Should().ThrowAsync<KeyNotFoundException>();
    }

    private static UpdateContractTemplateDto Update(bool isActive = true) => new()
    {
        Name = "New name",
        ContractType = "Fixed",
        TemplateContent = "New text",
        IsActive = isActive
    };
}
