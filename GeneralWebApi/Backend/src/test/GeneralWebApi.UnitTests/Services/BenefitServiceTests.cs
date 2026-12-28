using FluentAssertions;
using GeneralWebApi.Application.Services;
using GeneralWebApi.Domain.Entities.Anagraphy;
using GeneralWebApi.Domain.Entities.Benefits;
using GeneralWebApi.DTOs.Benefits;
using GeneralWebApi.Integration.Repository.BenefitsRepository;
using Moq;

namespace GeneralWebApi.UnitTests.Services;

public class BenefitServiceTests
{
    private readonly Mock<IBenefitRepository> _repository = new();
    private readonly BenefitService _service;
    private readonly Employee _employee = new() { Id = 5, SalaryCurrency = "USD" };
    private EmployeeBenefit? _added;

    public BenefitServiceTests()
    {
        _service = new BenefitService(_repository.Object);
        _repository.Setup(r => r.FindEmployeeAsync(5, It.IsAny<CancellationToken>())).ReturnsAsync(_employee);
        _repository.Setup(r => r.FindTypeAsync(1, It.IsAny<CancellationToken>())).ReturnsAsync(new BenefitType { Id = 1, Kind = BenefitKinds.OneTime });
        _repository.Setup(r => r.FindTypeAsync(3, It.IsAny<CancellationToken>())).ReturnsAsync(new BenefitType { Id = 3, Kind = BenefitKinds.Monthly });
        _repository.Setup(r => r.FindTypeAsync(4, It.IsAny<CancellationToken>())).ReturnsAsync(new BenefitType { Id = 4, Kind = BenefitKinds.Units });
        _repository.Setup(r => r.FindTypeAsync(9, It.IsAny<CancellationToken>())).ReturnsAsync(new BenefitType { Id = 9, IsActive = false });
        _repository.Setup(r => r.Add(It.IsAny<EmployeeBenefit>())).Callback<EmployeeBenefit>(b => _added = b);
        _repository.Setup(r => r.TrySaveAsync(It.IsAny<EmployeeBenefit>(), It.IsAny<int>(), It.IsAny<CancellationToken>())).ReturnsAsync(true);
        _repository.Setup(r => r.TrySaveTypeAsync(It.IsAny<CancellationToken>())).ReturnsAsync(true);
    }

    private static SaveEmployeeBenefitDto New(int type, decimal amount = 100, int? quantity = null, DateOnly? end = null) => new()
    {
        EmployeeId = 5, BenefitTypeId = type, Amount = amount, Quantity = quantity, StartDate = new DateOnly(2026, 5, 1), EndDate = end, Note = " "
    };

    [Fact]
    public async Task Save_KeepsOnlyWhatTheKindHas_InTheCurrencyOfTheSalary()
    {
        await _service.SaveAsync(null, New(1, 100.005m, quantity: 3, end: new DateOnly(2026, 6, 1)), null);

        _added.Should().BeEquivalentTo(new { EmployeeId = 5, Amount = 100.00m, Quantity = (int?)null, EndDate = (DateOnly?)null, Currency = "USD", Note = (string?)null });
    }

    public static TheoryData<SaveEmployeeBenefitDto> Wrong => new()
    {
        New(1, 0), New(1, -5), New(1, 1_000_001), New(3, end: new DateOnly(2026, 4, 30)), New(4), New(4, quantity: 0), New(4, quantity: 1001)
    };

    [Theory]
    [MemberData(nameof(Wrong))]
    public async Task Save_WrongValues_AreRefused(SaveEmployeeBenefitDto dto)
    {
        await _service.Invoking(s => s.SaveAsync(null, dto, null)).Should().ThrowAsync<ArgumentException>();
        _added.Should().BeNull();
    }

    [Fact]
    public async Task Save_InactiveType_IsRefusedOnlyWhenItIsNew()
    {
        await _service.Invoking(s => s.SaveAsync(null, New(9), null)).Should().ThrowAsync<InvalidOperationException>();

        _repository.Setup(r => r.FindAsync(7, It.IsAny<CancellationToken>())).ReturnsAsync(new EmployeeBenefit
        {
            Id = 7, EmployeeId = 5, BenefitTypeId = 9, BenefitType = new BenefitType { Id = 9, IsActive = false }
        });
        (await _service.SaveAsync(7, New(9, 50), null)).Amount.Should().Be(50);
    }

    [Fact]
    public async Task Managers_CannotChangeTheirOwn()
    {
        _repository.Setup(r => r.FindAsync(7, It.IsAny<CancellationToken>())).ReturnsAsync(new EmployeeBenefit { Id = 7, EmployeeId = 5 });

        await _service.Invoking(s => s.SaveAsync(null, New(1), 5)).Should().ThrowAsync<UnauthorizedAccessException>();
        await _service.Invoking(s => s.SaveAsync(7, New(1), 5)).Should().ThrowAsync<UnauthorizedAccessException>();
        await _service.Invoking(s => s.DeleteAsync(7, 5)).Should().ThrowAsync<UnauthorizedAccessException>();
        _repository.Verify(r => r.TrySaveAsync(It.IsAny<EmployeeBenefit>(), It.IsAny<int>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task Types_InUse_CannotBeDeleted_AndANewNameReplacesTheTranslation()
    {
        var type = new BenefitType { Id = 2, Name = "Bonus", Key = "Bonus" };
        _repository.Setup(r => r.FindTypeAsync(2, It.IsAny<CancellationToken>())).ReturnsAsync(type);
        _repository.Setup(r => r.IsTypeUsedAsync(2, It.IsAny<CancellationToken>())).ReturnsAsync(true);

        await _service.Invoking(s => s.DeleteTypeAsync(2)).Should().ThrowAsync<InvalidOperationException>();
        await _service.UpdateTypeAsync(2, new(null, false));
        type.Should().BeEquivalentTo(new { Key = "Bonus", IsActive = false, IsDeleted = false });
        await _service.UpdateTypeAsync(2, new(" Year-end bonus ", true));
        type.Should().BeEquivalentTo(new { Name = "Year-end bonus", Key = (string?)null, IsActive = true });
    }
}
