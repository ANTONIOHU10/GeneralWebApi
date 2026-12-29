using System.Text.Json;
using FluentAssertions;
using GeneralWebApi.Application.Features.Leave.Commands;
using GeneralWebApi.Application.Features.Leave.Handlers;
using GeneralWebApi.Application.Features.Leave.Queries;
using GeneralWebApi.Application.Services.Assistant.Tools;
using GeneralWebApi.DTOs.Leave;
using MediatR;
using Moq;

namespace GeneralWebApi.UnitTests.Services;

public class RequestLeaveToolTests
{
    private const int Asking = 7, Other = 8;
    private static readonly DateOnly Wednesday = new(2027, 3, 10);
    private readonly Mock<IMediator> _mediator = new();
    private DateTime _now = new(2027, 3, 10, 9, 0, 0, DateTimeKind.Utc);
    private readonly Proposals<CreateLeaveRequestDto> _proposals;

    public RequestLeaveToolTests() => _proposals = new Proposals<CreateLeaveRequestDto>(() => _now);

    [Theory]
    [InlineData("today", "2027-03-10")]
    [InlineData("tomorrow", "2027-03-11")]
    [InlineData("day_after_tomorrow", "2027-03-12")]
    [InlineData("this_week_friday", "2027-03-12")]
    [InlineData("this_week_sunday", "2027-03-14")]
    [InlineData("next_week_monday", "2027-03-15")]
    [InlineData("next week Friday", "2027-03-19")]
    [InlineData("in_2_weeks_tuesday", "2027-03-23")]
    [InlineData("this_week_monday", "2027-03-15")] // Already over, so the next one
    public void Read_CalculatesTheDay(string written, string expected)
    {
        var request = Read($$"""{"start":"{{written}}"}""")!;

        (request.Type, request.StartDate, request.EndDate).Should().Be(("Annual", DateOnly.Parse(expected), DateOnly.Parse(expected)));
    }

    [Fact]
    public void Read_AnIllnessCanBeOver() =>
        Read("""{"type":"Sick","start":"this_week_monday","end":"yesterday"}""")!.StartDate.Should().Be(new DateOnly(2027, 3, 8));

    [Theory]
    [InlineData("{}")]
    [InlineData("""{"start":"soon"}""")]
    [InlineData("""{"start_date":"2027-02-30"}""")]
    [InlineData("""{"start_date":20270310}""")]
    [InlineData("""{"start":"tomorrow","end":"when it is over"}""")] // Not silently one day
    public void Read_WithoutDaysThatCanBeRead_IsNoRequest(string arguments) => Read(arguments).Should().BeNull();

    [Theory]
    [InlineData("From 7 to 18 June", """{"start_date":"2027-06-07","end_date":"2027-06-18"}""", "2027-06-07", "2027-06-18")]
    [InlineData("Three days from 07/06", """{"start_date":"2027-06-07","end_date":"2027-06-09"}""", "2027-06-07", "2027-06-09")]
    [InlineData("Tomorrow", """{"start":"tomorrow","start_date":"2027-03-17"}""", "2027-03-11", "2027-03-11")]
    [InlineData("Tomorrow to the 15th", """{"start":"tomorrow","end_date":"2027-03-15"}""", "2027-03-11", "2027-03-15")]
    [InlineData("Next Friday", """{"when":"next_week_friday"}""", "2027-03-19", "2027-03-19")] // The name of another tool
    [InlineData("In 2 weeks, room 17", """{"start_date":"2027-03-24"}""", null, null)]
    [InlineData("On 17 June", """{"start_date":"2027-06-07"}""", null, null)]
    [InlineData("今天到31号", """{"start":"today","end":"31"}""", "2027-03-10", "2027-03-31")]
    [InlineData("今天到31号", """{"start":"today","end":"2027-03-31"}""", "2027-03-10", "2027-03-31")]
    [InlineData("今天到31号", """{"start":"today","end_date":"2028-01-31"}""", "2027-03-10", "2027-03-31")] // The month was guessed
    [InlineData("今天到五号", """{"start":"today","end_date":"2027-03-05"}""", "2027-03-10", "2027-04-05")]
    [InlineData("今天到12月三十一号", """{"start":"today","end_date":"2027-12-31"}""", "2027-03-10", "2027-12-31")]
    [InlineData("从5号开始请三天", """{"start_date":"2027-03-05","end_date":"2027-03-07"}""", "2027-04-05", "2027-04-07")]
    [InlineData("明天请三天", """{"start_date":"2027-03-03"}""", null, null)] // Three days, not the third
    [InlineData("从明天到年底", """{"start":"tomorrow","end":"end_of_year"}""", "2027-03-11", "2027-12-31")]
    [InlineData("From 7 June to the end of the month", """{"start_date":"2027-06-07","end":"end_of_month"}""", "2027-06-07", "2027-06-30")]
    [InlineData("Tomorrow", """{"start":"tomorrow","end":"31"}""", null, null)]
    [InlineData("到12月31号", """{"end_date":"2027-12-31"}""", null, null)]
    public void Read_TakesOnlyADateThatThePersonSaid(string question, string arguments, string? start, string? end)
    {
        var request = Read(arguments, question);

        (request?.StartDate, request?.EndDate).Should().Be((Parse(start), Parse(end)));

        static DateOnly? Parse(string? day) => day == null ? null : DateOnly.Parse(day);
    }

    [Fact]
    public async Task Tool_OnlyPreparesTheLeaveOfTheUser()
    {
        PreviewReturns(new LeavePreviewDto { WorkingDays = 1 });

        var result = await RunAsync("""{"start_date":"2027-06-07","userId":8}""");

        _mediator.Verify(m => m.Send(It.Is<PreviewLeaveRequestQuery>(q => q.UserId == Asking && q.CreateDto.StartDate == new DateOnly(2027, 6, 7)), It.IsAny<CancellationToken>()));
        _mediator.VerifyNoOtherCalls();
        _proposals.Take(result.Proposal!.Id, Asking)!.StartDate.Should().Be(new DateOnly(2027, 6, 7));
    }

    [Fact]
    public async Task Tool_WhenTheLeaveIsNotPossible_SaysWhyAndHasNothingToConfirm()
    {
        _mediator.Setup(m => m.Send(It.IsAny<PreviewLeaveRequestQuery>(), It.IsAny<CancellationToken>())).ThrowsAsync(new InvalidOperationException("Too few days"));

        var result = await RunAsync("""{"start_date":"2027-06-07"}""");

        result.Problem.Should().Be("Too few days");
        result.Proposal.Should().BeNull();
    }

    [Fact]
    public async Task Tool_WithoutTheFirstDay_SaysTheLastOne()
    {
        var result = await RunAsync("""{"end_date":"2027-06-07"}""");

        (result.Proposal, result.To).Should().Be((null, new DateOnly(2027, 6, 7)));
    }

    [Fact]
    public async Task Tool_WithoutAnEmployee_HasNothingToConfirm()
    {
        PreviewReturns(null);

        (await RunAsync("""{"start_date":"2027-06-07"}""")).HasEmployee.Should().BeFalse();
    }

    [Fact]
    public async Task Confirm_RequestsWhatWasPrepared_OnlyOnce()
    {
        var prepared = new CreateLeaveRequestDto { Type = "Annual", StartDate = Wednesday, EndDate = Wednesday };
        var id = _proposals.Add(Asking, prepared);
        var saved = new LeaveRequestDto { Id = 5 };
        _mediator.Setup(m => m.Send(It.Is<CreateLeaveRequestCommand>(c => c.UserId == Asking && c.CreateDto == prepared), It.IsAny<CancellationToken>())).ReturnsAsync(saved);

        (await ConfirmAsync(id, Asking)).Should().BeSameAs(saved);

        await FluentActions.Awaiting(() => ConfirmAsync(id, Asking)).Should().ThrowAsync<InvalidOperationException>();
        _mediator.Verify(m => m.Send(It.IsAny<CreateLeaveRequestCommand>(), It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task Confirm_AnotherPersonCannot_AndDoesNotUseItUp()
    {
        var id = _proposals.Add(Asking, new CreateLeaveRequestDto());

        await FluentActions.Awaiting(() => ConfirmAsync(id, Other)).Should().ThrowAsync<InvalidOperationException>();
        _mediator.VerifyNoOtherCalls();
        _proposals.Take(id, Asking).Should().NotBeNull();
    }

    [Fact]
    public void Proposals_Expire()
    {
        var id = _proposals.Add(Asking, new CreateLeaveRequestDto());
        _now += Proposals<CreateLeaveRequestDto>.Lifetime;

        _proposals.Take(id, Asking).Should().BeNull();
    }

    private void PreviewReturns(LeavePreviewDto? preview) =>
        _mediator.Setup(m => m.Send(It.IsAny<PreviewLeaveRequestQuery>(), It.IsAny<CancellationToken>())).ReturnsAsync(preview);

    private Task<LeaveRequestDto> ConfirmAsync(string id, int userId) =>
        new ConfirmLeaveProposalCommandHandler(_proposals, _mediator.Object).Handle(new ConfirmLeaveProposalCommand { ProposalId = id, UserId = userId }, default);

    private Task<GeneralWebApi.DTOs.Assistant.AssistantToolResultDto> RunAsync(string arguments) =>
        new RequestLeaveTool(_mediator.Object, _proposals).RunAsync(Arguments(arguments), "On 7 June", new(Asking, "User"), default);

    private static CreateLeaveRequestDto? Read(string arguments, string question = "On 30 February 2027") => RequestLeaveTool.Read(Arguments(arguments), question, Wednesday);

    private static Dictionary<string, JsonElement> Arguments(string json) => JsonSerializer.Deserialize<Dictionary<string, JsonElement>>(json)!;
}
