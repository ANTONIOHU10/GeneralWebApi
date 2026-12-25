using GeneralWebApi.Messaging.Configuration;
using RabbitMQ.Client.Exceptions;

namespace GeneralWebApi.Messaging.Health;

/// <summary>
/// Turns nested RabbitMQ / MassTransit connection exceptions into a single readable sentence.
/// </summary>
public static class RabbitMqConnectionError
{
    public static string Describe(Exception exception, RabbitMqSettings settings)
    {
        var address = $"{settings.Host}:{settings.Port}";
        var causes = Flatten(exception).ToList();

        if (causes.Any(e => e is AuthenticationFailureException or PossibleAuthenticationFailureException))
        {
            return $"RabbitMQ at {address} rejected the login for user '{settings.Username}'. Check RabbitMq:Username and RabbitMq:Password.";
        }

        if (causes.Any(e => e is BrokerUnreachableException or ConnectFailureException))
        {
            return $"Cannot connect to RabbitMQ at {address}. Is it running? (docker compose up -d rabbitmq)";
        }

        return $"RabbitMQ error at {address}: {exception.GetBaseException().Message}";
    }

    private static IEnumerable<Exception> Flatten(Exception exception)
    {
        yield return exception;

        var children = exception is AggregateException aggregate
            ? aggregate.InnerExceptions
            : (IEnumerable<Exception>)(exception.InnerException is null ? [] : [exception.InnerException]);

        foreach (var nested in children.SelectMany(Flatten))
        {
            yield return nested;
        }
    }
}
