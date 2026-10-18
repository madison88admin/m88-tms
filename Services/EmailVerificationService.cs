using System.Net;
using System.Net.Mail;
using System.Security.Cryptography;
using System.Text;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Options;
using SupervisorValidation.Models;

namespace SupervisorValidation.Services;

public sealed class EmailVerificationService(
    IMemoryCache cache,
    IOptions<EmailSettings> emailOptions,
    IOptions<OtpOptions> otpOptions)
    : IEmailVerificationService
{
    private static readonly TimeSpan CodeLifetime = TimeSpan.FromMinutes(10);
    private static readonly TimeSpan ResendCooldown = TimeSpan.FromSeconds(60);
    private const int MaximumAttempts = 5;

    private readonly EmailSettings _email = emailOptions.Value;
    private readonly OtpOptions _otp = otpOptions.Value;

    private static readonly object CacheLock = new();

    public async Task SendCodeAsync(
        string email,
        CancellationToken cancellationToken = default)
    {
        EnsureSmtpConfigured();

        if (Encoding.UTF8.GetByteCount(_otp.SigningKey ?? string.Empty) < 32)
            throw new InvalidOperationException("Otp:SigningKey must contain at least 32 bytes; configure it in User Secrets or environment variables.");

        var normalizedEmail = email.Trim().ToLowerInvariant();

        var cooldownKey = $"otp-cooldown:{normalizedEmail}";
        var codeKey = $"otp-code:{normalizedEmail}";

        lock (CacheLock)
        {
            if (cache.TryGetValue(cooldownKey, out _))
                throw new OtpRateLimitException("Please wait before requesting another code.", (int)ResendCooldown.TotalSeconds);

            cache.Set(cooldownKey, true, ResendCooldown);
            cache.Remove(codeKey);
        }

        var code = RandomNumberGenerator
            .GetInt32(0, 1_000_000)
            .ToString("D6");

        try
        {
            await SendMessageAsync(
                normalizedEmail,
                "Madison 88 Verification Code",
                $"Your verification code is {code}. It expires in 10 minutes.",
                cancellationToken);
        }
        catch
        {
            lock (CacheLock)
            {
                cache.Remove(cooldownKey);
            }
            throw;
        }

        var state = new OtpState(HashCode(normalizedEmail, code));

        lock (CacheLock)
        {
            cache.Set(codeKey, state, CodeLifetime);
        }
    }

    public async Task SendPasswordResetLinkAsync(
        string email,
        string resetLink,
        CancellationToken cancellationToken = default)
    {
        EnsureSmtpConfigured();
        if (!MailAddress.TryCreate(email, out var recipient))
            throw new ArgumentException("A valid recipient email address is required.", nameof(email));
        if (!Uri.TryCreate(resetLink, UriKind.Absolute, out var resetUri)
            || resetUri.Scheme != Uri.UriSchemeHttps)
            throw new ArgumentException("A valid HTTPS password reset link is required.", nameof(resetLink));

        var body = string.Join(
            Environment.NewLine + Environment.NewLine,
            "We received a request to change the password for your Madison88 account.",
            $"Choose a new password using this link: {resetLink}",
            "This link can only be used once. If you did not request a password change, you can ignore this email.");

        await SendMessageAsync(
            recipient.Address,
            "Madison88 Password Reset",
            body,
            cancellationToken);
    }

    public Task<OtpVerificationResult> VerifyCodeAsync(
        string email,
        string code,
        CancellationToken cancellationToken = default)
    {
        var key = $"otp-code:{email.Trim().ToLowerInvariant()}";

        lock (CacheLock)
        {
            if (!cache.TryGetValue(key, out OtpState? state) || state is null)
            {
                return Task.FromResult(
                    OtpVerificationResult.NotFoundOrExpired);
            }

            state.Attempts++;

            var suppliedHash = Convert.FromHexString(
                HashCode(email.Trim().ToLowerInvariant(), code));

            var expectedHash = Convert.FromHexString(state.Hash);

            if (CryptographicOperations.FixedTimeEquals(
                suppliedHash,
                expectedHash))
            {
                cache.Remove(key);

                return Task.FromResult(
                    OtpVerificationResult.Verified);
            }

            if (state.Attempts >= MaximumAttempts)
            {
                cache.Remove(key);

                return Task.FromResult(
                    OtpVerificationResult.AttemptsExceeded);
            }

            return Task.FromResult(
                OtpVerificationResult.Invalid);
        }
    }


    private async Task SendMessageAsync(
        string email,
        string subject,
        string body,
        CancellationToken cancellationToken)
    {
        using var smtp = new SmtpClient(
            _email.Host,
            _email.Port)
        {
            EnableSsl = true,
            UseDefaultCredentials = false,
            Credentials = new NetworkCredential(
                _email.Email,
                _email.Password)
        };

        using var message = new MailMessage();

        message.From = new MailAddress(
            _email.Email,
            "Madison 88");

        message.To.Add(email);
        message.Subject = subject;
        message.Body = body;

        cancellationToken.ThrowIfCancellationRequested();

        try
        {
            await smtp.SendMailAsync(message, cancellationToken);
        }
        catch (SmtpException exception)
        {
            throw new EmailDeliveryException(
                "The verification email could not be delivered. Check the SMTP settings and try again.",
                exception.StatusCode,
                exception);
        }
    }

    private void EnsureSmtpConfigured()
    {
        if (string.IsNullOrWhiteSpace(_email.Email) || string.IsNullOrWhiteSpace(_email.Password))
            throw new InvalidOperationException("EmailSettings:Email and EmailSettings:Password must be configured in User Secrets or environment variables.");

        if (!MailAddress.TryCreate(_email.Email, out _))
            throw new InvalidOperationException("EmailSettings:Email must be a valid sender email address.");

        if (string.IsNullOrWhiteSpace(_email.Host) || _email.Port is < 1 or > 65535)
            throw new InvalidOperationException("EmailSettings:Host and a valid EmailSettings:Port must be configured.");
    }

    private string HashCode(
        string email,
        string code)
    {
        var key = Encoding.UTF8.GetBytes(_otp.SigningKey);
        var value = Encoding.UTF8.GetBytes($"{email}:{code}");

        return Convert.ToHexString(
            HMACSHA256.HashData(key, value));
    }

    private sealed class OtpState(string hash)
    {
        public string Hash { get; } = hash;
        public int Attempts { get; set; }
    }
}
