using System.Security.Claims;
using GeneralWebApi.Application.Features.Assistant.Queries;
using GeneralWebApi.Contracts.Common;
using GeneralWebApi.DTOs.Assistant;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace GeneralWebApi.WebApi.Controllers.Business;

/// <summary>
/// Answers questions from the policies of the company that the user can read, or with the own data of the user
/// </summary>
[ApiController]
[Route("api/v1/assistant")]
[Authorize(Policy = "AllRoles")]
[EnableRateLimiting("Default")]
public class AssistantController : ControllerBase
{
    private readonly IMediator _mediator;

    public AssistantController(IMediator mediator)
    {
        _mediator = mediator;
    }

    /// <summary>
    /// A POST because a question can be personal and must not be in an address
    /// </summary>
    [HttpPost("questions")]
    public async Task<ActionResult<ApiResponse<AssistantAnswerDto>>> Ask([FromBody] AskAssistantDto asked, CancellationToken cancellationToken)
    {
        try
        {
            var result = await _mediator.Send(new AskAssistantQuery
            {
                Asked = asked,
                UserId = int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!),
                Role = User.FindFirstValue(ClaimTypes.Role)
            }, cancellationToken);
            return Ok(ApiResponse<AssistantAnswerDto>.SuccessResult(result, "Question answered successfully"));
        }
        catch (UnauthorizedAccessException ex)
        {
            // The middleware answers 401, which means "log in again" to the frontend
            return StatusCode(403, ApiResponse<object>.Forbidden(ex.Message));
        }
    }
}
