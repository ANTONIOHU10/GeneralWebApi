using System.Text.Json;
using FluentAssertions;
using GeneralWebApi.Application.Features.Leave.Queries;
using GeneralWebApi.Application.Services.Assistant.Tools;
using GeneralWebApi.DTOs.Leave;
using MediatR;
using Moq;

namespace GeneralWebApi.UnitTests.Services;

public class AssistantToolsTests
{
    private static readonly AssistantUser User = new(7, "User");
    private readonly Mock<IMediator> _mediator = new();
    private readonly MyLeaveDto _leave = new()
    {
        HasEmployee = true,
        Balances = [new() { Year = 2026, RemainingDays = 4.5m }],
        Requests = [Leave(1, 2025, "Sick", "Approved"), Leave(2, 2026, "Annual", "Pending"), Leave(3, 2026, "Annual", "Rejected")]
    };

    public AssistantToolsTests() =>
        // Only the leave of the user who asks
        _mediator.Setup(m => m.Send(It.Is<GetMyLeaveQuery>(q => q.UserId == User.Id), It.IsAny<CancellationToken>())).ReturnsAsync(_leave);

    [Fact]
    public async Task Balance_IsTheOneOfTheUser()
    {
        // A user in the arguments must change nothing
        var result = await new MyLeaveBalanceTool(_mediator.Object).RunAsync(Arguments("""{"userId":1}"""), "?", User, default);

        result.HasEmployee.Should().BeTrue();
        result.Balances.Should().Equal(_leave.Balances);
        result.Requests.Should().BeNull();
    }

    [Theory]
    [InlineData("{}", 3, 2, 1)]
    [InlineData("""{"status":"pending"}""", 2)]
    [InlineData("""{"type":"Annual","year":2026}""", 3, 2)]
    [InlineData("""{"year":"2025"}""", 1)] // Small models write numbers as texts
    [InlineData("""{"status":"Lost","type":null,"year":"soon"}""", 3, 2, 1)] // What cannot be right is no filter
    public async Task Requests_AreFilteredWithTheLatestFirst(string arguments, params int[] expected)
    {
        var result = await Requests(arguments);

        result.Requests!.Select(r => r.Id).Should().Equal(expected);
        result.TotalRequests.Should().Be(expected.Length);
    }

    [Fact]
    public async Task Requests_NameTheFiltersThatWereUsed()
    {
        var result = await Requests("""{"status":"approved","type":"Holiday","year":2025}""");

        (result.Status, result.Type, result.Year).Should().Be(("Approved", null, 2025));
    }

    [Fact]
    public async Task Requests_AreNotAllInTheListWhenThereAreMany()
    {
        _leave.Requests = Enumerable.Range(1, 15).Select(id => Leave(id, 2026, "Annual", "Approved")).ToList();

        var result = await Requests("{}");

        result.Requests.Should().HaveCount(MyLeaveRequestsTool.MaxRequests);
        result.Requests![0].Id.Should().Be(15);
        result.TotalRequests.Should().Be(15);
    }

    private Task<GeneralWebApi.DTOs.Assistant.AssistantToolResultDto> Requests(string arguments) =>
        new MyLeaveRequestsTool(_mediator.Object).RunAsync(Arguments(arguments), "?", User, default);

    private static Dictionary<string, JsonElement> Arguments(string json) => JsonSerializer.Deserialize<Dictionary<string, JsonElement>>(json)!;

    private static LeaveRequestDto Leave(int id, int year, string type, string status) =>
        new() { Id = id, Type = type, Status = status, StartDate = new DateOnly(year, 3, id), EndDate = new DateOnly(year, 3, id) };
}
