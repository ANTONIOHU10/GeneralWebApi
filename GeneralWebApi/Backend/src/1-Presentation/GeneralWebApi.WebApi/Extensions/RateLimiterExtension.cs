using System.Security.Claims;
using System.Threading.RateLimiting;
using GeneralWebApi.Contracts.Common;
using Microsoft.AspNetCore.RateLimiting;

namespace GeneralWebApi.Extensions;

public static class RateLimiterExtension
{
    public static IServiceCollection AddCustomRateLimiter(this IServiceCollection services)
    {

        services.AddRateLimiter(options =>
        {
            options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;

            // custom the rejection response
            options.OnRejected = async (context, cancellationToken) =>
            {
                context.HttpContext.Response.StatusCode = StatusCodes.Status429TooManyRequests;
                context.HttpContext.Response.ContentType = "application/json";

                var response = ApiResponse<object>.ErrorResult(
                    error: "Too many requests",
                    statusCode: StatusCodes.Status429TooManyRequests,
                    message: "Rate limit exceeded. Please try again later."
                );

                await context.HttpContext.Response.WriteAsJsonAsync(response);
            };

            // Counted for each user, or each address before the login: nobody uses up the requests of the others
            options.AddPolicy("Default", context =>
            {
                return RateLimitPartition.GetTokenBucketLimiter(GetClient(context), _ =>
                new TokenBucketRateLimiterOptions
                {
                    // token bucket limiter
                    TokenLimit = 60,
                    // replenishment period
                    ReplenishmentPeriod = TimeSpan.FromSeconds(60),
                    TokensPerPeriod = 60,
                    AutoReplenishment = true
                }

                );

            });

            // Fewer, because each request can be a guess of a password
            options.AddPolicy("Login", context => RateLimitPartition.GetFixedWindowLimiter(GetAddress(context), _ =>
                new FixedWindowRateLimiterOptions { PermitLimit = 10, Window = TimeSpan.FromMinutes(1) }));
        });

        return services;
    }

    private static string GetClient(HttpContext context) =>
        context.User.FindFirstValue(ClaimTypes.NameIdentifier) is { } userId ? $"user:{userId}" : GetAddress(context);

    // Behind a proxy this needs ASPNETCORE_FORWARDEDHEADERS_ENABLED, see the deployment guide
    private static string GetAddress(HttpContext context) => $"address:{context.Connection.RemoteIpAddress}";
}