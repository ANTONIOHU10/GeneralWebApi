using System.Diagnostics;
using GeneralWebApi.Logging.Templates;
using MediatR;
using Microsoft.Extensions.Logging;

namespace GeneralWebApi.Application.Behaviors;

/// <summary>
/// Runs around every MediatR handler and logs its name, duration and outcome.
/// The content of the request is never logged: it can hold passwords or personal data.
/// </summary>
public class RequestLoggingBehavior<TRequest, TResponse> : IPipelineBehavior<TRequest, TResponse>
    where TRequest : notnull
{
    private const int SlowRequestMs = 1000;

    private readonly ILogger<RequestLoggingBehavior<TRequest, TResponse>> _logger;

    public RequestLoggingBehavior(ILogger<RequestLoggingBehavior<TRequest, TResponse>> logger)
    {
        _logger = logger;
    }

    public async Task<TResponse> Handle(TRequest request, RequestHandlerDelegate<TResponse> next, CancellationToken cancellationToken)
    {
        var name = typeof(TRequest).Name;
        var stopwatch = Stopwatch.StartNew();

        try
        {
            var response = await next(cancellationToken);

            var elapsedMs = stopwatch.ElapsedMilliseconds;
            if (elapsedMs >= SlowRequestMs)
            {
                _logger.LogWarning(LogTemplates.RequestSlow, name, elapsedMs);
            }
            else
            {
                _logger.LogDebug(LogTemplates.RequestCompleted, name, elapsedMs);
            }

            return response;
        }
        catch (Exception) when (cancellationToken.IsCancellationRequested)
        {
            _logger.LogDebug(LogTemplates.RequestCancelled, name, stopwatch.ElapsedMilliseconds);
            throw;
        }
        catch (Exception ex)
        {
            // GlobalExceptionMiddleware logs the message and the stack trace
            _logger.LogWarning(LogTemplates.RequestFailed, name, stopwatch.ElapsedMilliseconds, ex.GetType().Name);
            throw;
        }
    }
}
