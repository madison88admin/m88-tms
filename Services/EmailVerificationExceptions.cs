using System.Net.Mail;

namespace SupervisorValidation.Services;

public sealed class OtpRateLimitException(string message, int retryAfterSeconds) : Exception(message)
{
    public int RetryAfterSeconds { get; } = retryAfterSeconds;
}

public sealed class EmailDeliveryException(
    string message,
    SmtpStatusCode smtpStatusCode,
    Exception innerException) : Exception(message, innerException)
{
    public SmtpStatusCode SmtpStatusCode { get; } = smtpStatusCode;
}
