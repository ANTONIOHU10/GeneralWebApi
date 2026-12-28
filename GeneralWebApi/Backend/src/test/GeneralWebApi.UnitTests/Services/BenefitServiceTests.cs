using FluentAssertions;
using GeneralWebApi.Application.Configuration;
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
    private readonly CompanySettings _settings = new();
    private EmployeeBenefit? _added;

    public BenefitServiceTests()
    {
        var settings = new Mock<ICompanySettingsService>();
        settings.Setup(s => s.GetAsync(It.IsAny<CancellationToken>())).ReturnsAsync(_settings);
        _service = new BenefitService(_repository.Object, settings.Object);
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

    private static BenefitCandidate Candidate(int id, DateTime? hired = null, DateTime? left = null, string type = "FullTime") =>
        new(id, $"Employee {id}", null, type, null, hired ?? new DateTime(2020, 1, 1), left, false);

    private void SetCandidates(params BenefitCandidate[] candidates) => _repository
        .Setup(r => r.GetCandidatesAsync(It.IsAny<BenefitPeriod>(), It.IsAny<int>(), It.IsAny<int?>(), It.IsAny<List<int>?>(), It.IsAny<CancellationToken>()))
        .ReturnsAsync([.. candidates]);

    [Fact]
    public async Task Vouchers_AreEstimated_FromWorkingDaysAndLeave()
    {
        // June 2026 has 22 days from Monday to Friday, without the 2nd and the 24th, on which the company is closed, 20
        _settings.CompanyHolidays = [new() { Day = "06-24", Name = "Patron saint" }];
        SetCandidates(Candidate(1), Candidate(2, hired: new(2026, 6, 15)), Candidate(3, left: new(2026, 6, 5), type: "PartTime"), Candidate(4));
        _repository.Setup(r => r.GetApprovedLeaveAsync(It.IsAny<List<int>>(), new(2026, 6, 1), new(2026, 6, 30), It.IsAny<CancellationToken>())).ReturnsAsync(
        [
            new(1, new(2026, 5, 28), new(2026, 6, 3)), // The 1st and the 3rd
            new(1, new(2026, 6, 10), new(2026, 6, 10)), new(1, new(2026, 6, 10), new(2026, 6, 10)), // Two halves of a day
            new(3, new(2026, 6, 5), new(2026, 6, 9)) // Only one day before the last one
        ]);

        var preview = await _service.PreviewBatchAsync(4, new(2026, 6, 17), null, null, exceptEmployeeId: 4);

        preview.Employees.Select(e => (e.EmployeeId, e.WorkingDays, e.LeaveDays, e.IsPartTime)).Should().Equal(
            (1, 20, 3, false), (2, 11, 0, false), (3, 4, 1, true));
    }

    [Fact]
    public async Task Batch_OfTooMany_ShowsNobody()
    {
        SetCandidates([.. Enumerable.Range(1, 2001).Select(i => Candidate(i))]);
        (await _service.PreviewBatchAsync(1, new(2026, 6, 17), null, null, null)).Should().BeEquivalentTo(new { TooMany = true, Employees = Array.Empty<object>() });
    }

    private static SaveBenefitBatchDto NewBatch(int type, params SaveBenefitBatchRowDto[] rows) => new()
    {
        BenefitTypeId = type, StartDate = new(2026, 6, 17), EndDate = new(2026, 7, 1), Note = " Christmas ", Employees = [.. rows]
    };

    [Fact]
    public async Task Batch_IsSavedTogether_WithWhatTheKindHas()
    {
        SetCandidates(Candidate(1), Candidate(2));
        List<EmployeeBenefit>? saved = null;
        _repository.Setup(r => r.TrySaveBatchAsync(It.IsAny<BenefitPeriod>(), It.IsAny<List<EmployeeBenefit>>(), It.Is<HashSet<int>>(e => e.SetEquals(new[] { 2 })), It.IsAny<CancellationToken>()))
            .Callback<BenefitPeriod, List<EmployeeBenefit>, HashSet<int>, CancellationToken>((_, b, _, _) => saved = b).ReturnsAsync(true);

        (await _service.SaveBatchAsync(NewBatch(1, new(1, 500, 3, false), new(2, 600, null, true)), null)).Count.Should().Be(2);

        saved!.Select(b => (b.EmployeeId, b.Amount, b.Quantity, b.EndDate, b.Currency, b.Note)).Should().Equal(
            (1, 500, null, null, "EUR", "Christmas"), (2, 600, null, null, "EUR", "Christmas"));
    }

    [Fact]
    public async Task Batch_WithOneWrongRow_IsRefused()
    {
        SetCandidates(Candidate(1));
        async Task RefusedAsync<T>(SaveBenefitBatchDto batch, int? notFor = null) where T : Exception =>
            await _service.Invoking(s => s.SaveBatchAsync(batch, notFor)).Should().ThrowAsync<T>();

        await RefusedAsync<ArgumentException>(NewBatch(1));
        await RefusedAsync<ArgumentException>(NewBatch(1, new(1, 5, null, false), new(1, 5, null, false)));
        await RefusedAsync<ArgumentException>(NewBatch(1, new(1, 5, null, false), new(2, 0, null, false)));
        await RefusedAsync<ArgumentException>(NewBatch(4, new SaveBenefitBatchRowDto(1, 5, null, false)));
        await RefusedAsync<UnauthorizedAccessException>(NewBatch(1, new SaveBenefitBatchRowDto(1, 5, null, false)), 1);
        await RefusedAsync<InvalidOperationException>(NewBatch(9, new SaveBenefitBatchRowDto(1, 5, null, false)));
        await RefusedAsync<InvalidOperationException>(NewBatch(1, new(1, 5, null, false), new(2, 5, null, false))); // 2 does not work here
        await RefusedAsync<InvalidOperationException>(NewBatch(1, new SaveBenefitBatchRowDto(1, 5, null, false))); // The repository says no
    }
}
