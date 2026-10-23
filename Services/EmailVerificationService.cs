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
    private readonly EmailSettings _email = emailOptions.Value;
    private readonly OtpOptions _otp = otpOptions.Value;

    private static readonly object CacheLock = new();

    public async Task SendCodeAsync(
        string email,
        CancellationToken cancellationToken = default)
    {
        await SendCodeAsync(email, "registration", cancellationToken);
    }

    public async Task SendPasswordResetCodeAsync(
        string email,
        CancellationToken cancellationToken = default)
    {
        await SendCodeAsync(email, "password-recovery", cancellationToken);
    }

    private async Task SendCodeAsync(
        string email,
        string purpose,
        CancellationToken cancellationToken)
    {
        EnsureSmtpConfigured();
        EnsureOtpConfigured();

        var normalizedEmail = email.Trim().ToLowerInvariant();

        var cooldown = TimeSpan.FromSeconds(_otp.ResendCooldownSeconds);
        var cooldownKey = $"otp-cooldown:{purpose}:{normalizedEmail}";
        var codeKey = GetCodeKey(purpose, normalizedEmail);

        lock (CacheLock)
        {
            if (cache.TryGetValue(cooldownKey, out _))
                throw new OtpRateLimitException("Please wait before requesting another code.", _otp.ResendCooldownSeconds);

            cache.Set(cooldownKey, true, cooldown);
            cache.Remove(codeKey);
            if (purpose == "password-recovery")
                ClearPasswordResetTicketForEmail(normalizedEmail);
        }

        var code = RandomNumberGenerator
            .GetInt32(0, 1_000_000)
            .ToString("D6");

        try
        {
            await SendMessageAsync(
                normalizedEmail,
                purpose == "password-recovery" ? "Madison88 Password Reset Code" : "Madison 88 Verification Code",
                $"Your one-time code is {code}. It expires in {_otp.CodeLifetimeMinutes} minutes. If you did not request this code, you can ignore this email.",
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

        var state = new OtpState(HashCode(purpose, normalizedEmail, code));

        lock (CacheLock)
        {
            cache.Set(codeKey, state, TimeSpan.FromMinutes(_otp.CodeLifetimeMinutes));
        }
    }

    public Task<OtpVerificationResult> VerifyCodeAsync(
        string email,
        string code,
        CancellationToken cancellationToken = default)
    {
        return VerifyCodeAsync(email, code, "registration", cancellationToken);
    }

    public async Task<(OtpVerificationResult Result, string? ResetTicket)> VerifyPasswordResetCodeAsync(
        string email,
        string code,
        CancellationToken cancellationToken = default)
    {
        var result = await VerifyCodeAsync(email, code, "password-recovery", cancellationToken);
        if (result != OtpVerificationResult.Verified)
            return (result, null);

        var normalizedEmail = email.Trim().ToLowerInvariant();
        var ticket = Convert.ToBase64String(RandomNumberGenerator.GetBytes(32))
            .TrimEnd('=')
            .Replace('+', '-')
            .Replace('/', '_');
        lock (CacheLock)
        {
            ClearPasswordResetTicketForEmail(normalizedEmail);
            cache.Set(GetTicketKey(ticket), new PasswordResetTicketState(normalizedEmail), TimeSpan.FromMinutes(_otp.CodeLifetimeMinutes));
            cache.Set(GetEmailTicketKey(normalizedEmail), ticket, TimeSpan.FromMinutes(_otp.CodeLifetimeMinutes));
        }
        return (OtpVerificationResult.Verified, ticket);
    }

    private Task<OtpVerificationResult> VerifyCodeAsync(
        string email,
        string code,
        string purpose,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        EnsureOtpConfigured();
        var normalizedEmail = email.Trim().ToLowerInvariant();
        var key = GetCodeKey(purpose, normalizedEmail);

        lock (CacheLock)
        {
            if (!cache.TryGetValue(key, out OtpState? state) || state is null)
            {
                return Task.FromResult(OtpVerificationResult.NotFoundOrExpired);
            }

            state.Attempts++;

            var suppliedHash = Convert.FromHexString(
                HashCode(purpose, normalizedEmail, code));

            var expectedHash = Convert.FromHexString(state.Hash);

            if (CryptographicOperations.FixedTimeEquals(
                suppliedHash,
                expectedHash))
            {
                cache.Remove(key);

                return Task.FromResult(
                    OtpVerificationResult.Verified);
            }

            if (state.Attempts >= _otp.MaximumAttempts)
            {
                cache.Remove(key);
                return Task.FromResult(
                    OtpVerificationResult.AttemptsExceeded);
            }

            return Task.FromResult(
                OtpVerificationResult.Invalid);
        }
    }

    public bool HasValidPasswordResetTicket(string? resetTicket)
    {
        if (!IsValidTicketFormat(resetTicket)) return false;
        lock (CacheLock)
            return cache.TryGetValue(GetTicketKey(resetTicket!), out PasswordResetTicketState? ticket)
                && ticket is not null
                && !string.IsNullOrWhiteSpace(ticket.RecoveryAccessToken);
    }

    public bool SetPasswordResetAccessToken(string resetTicket, string accessToken)
    {
        if (!IsValidTicketFormat(resetTicket) || string.IsNullOrWhiteSpace(accessToken))
            return false;
        lock (CacheLock)
        {
            var ticketKey = GetTicketKey(resetTicket!);
            if (!cache.TryGetValue(ticketKey, out PasswordResetTicketState? ticket) || ticket is null)
                return false;
            if (!cache.TryGetValue(GetEmailTicketKey(ticket.Email), out string? currentTicket)
                || !string.Equals(currentTicket, resetTicket, StringComparison.Ordinal))
                return false;

            ticket.RecoveryAccessToken = accessToken;
            return true;
        }
    }

    public string? ConsumePasswordResetAccessToken(string? resetTicket)
    {
        if (!IsValidTicketFormat(resetTicket)) return null;
        lock (CacheLock)
        {
            var ticketKey = GetTicketKey(resetTicket!);
            if (!cache.TryGetValue(ticketKey, out PasswordResetTicketState? ticket)
                || ticket is null
                || string.IsNullOrWhiteSpace(ticket.RecoveryAccessToken))
                return null;

            cache.Remove(ticketKey);
            var emailTicketKey = GetEmailTicketKey(ticket.Email);
            if (cache.TryGetValue(emailTicketKey, out string? currentTicket)
                && string.Equals(currentTicket, resetTicket, StringComparison.Ordinal))
                cache.Remove(emailTicketKey);
            return ticket.RecoveryAccessToken;
        }
    }

    public void RemovePasswordResetTicket(string? resetTicket)
    {
        if (!IsValidTicketFormat(resetTicket)) return;
        lock (CacheLock)
        {
            var ticketKey = GetTicketKey(resetTicket!);
            if (!cache.TryGetValue(ticketKey, out PasswordResetTicketState? ticket) || ticket is null)
                return;

            cache.Remove(ticketKey);
            var emailTicketKey = GetEmailTicketKey(ticket.Email);
            if (cache.TryGetValue(emailTicketKey, out string? currentTicket)
                && string.Equals(currentTicket, resetTicket, StringComparison.Ordinal))
                cache.Remove(emailTicketKey);
        }
    }

    private void ClearPasswordResetTicketForEmail(string normalizedEmail)
    {
        var emailTicketKey = GetEmailTicketKey(normalizedEmail);
        if (cache.TryGetValue(emailTicketKey, out string? existingTicket) && !string.IsNullOrWhiteSpace(existingTicket))
            cache.Remove(GetTicketKey(existingTicket));
        cache.Remove(emailTicketKey);
    }

    private static string GetCodeKey(string purpose, string normalizedEmail) => $"otp-code:{purpose}:{normalizedEmail}";
    private static string GetTicketKey(string ticket) => $"password-reset-ticket:{ticket}";
    private static string GetEmailTicketKey(string normalizedEmail) => $"password-reset-email-ticket:{normalizedEmail}";

    private static bool IsValidTicketFormat(string? ticket) =>
        ticket is { Length: 43 } && ticket.All(character =>
            char.IsAsciiLetterOrDigit(character) || character is '-' or '_');

    private void EnsureOtpConfigured()
    {
        if (Encoding.UTF8.GetByteCount(_otp.SigningKey ?? string.Empty) < 32)
            throw new InvalidOperationException("Otp:SigningKey must contain at least 32 bytes; configure it in User Secrets or environment variables.");
        if (_otp.CodeLifetimeMinutes is < 5 or > 10)
            throw new InvalidOperationException("Otp:CodeLifetimeMinutes must be between 5 and 10.");
        if (_otp.MaximumAttempts is < 1 or > 10)
            throw new InvalidOperationException("Otp:MaximumAttempts must be between 1 and 10.");
        if (_otp.ResendCooldownSeconds is < 30 or > 3600)
            throw new InvalidOperationException("Otp:ResendCooldownSeconds must be between 30 and 3600.");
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
        string purpose,
        string email,
        string code)
    {
        var key = Encoding.UTF8.GetBytes(_otp.SigningKey);
        var value = Encoding.UTF8.GetBytes($"{purpose}:{email}:{code}");

        return Convert.ToHexString(
            HMACSHA256.HashData(key, value));
    }

    private sealed class OtpState(string hash)
    {
        public string Hash { get; } = hash;
        public int Attempts { get; set; }
    }

    private sealed class PasswordResetTicketState(string email)
    {
        public string Email { get; } = email;
        public string? RecoveryAccessToken { get; set; }
    }
}
