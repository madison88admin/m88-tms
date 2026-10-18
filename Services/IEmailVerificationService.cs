namespace SupervisorValidation.Services;

public interface IEmailVerificationService
{
    Task SendCodeAsync(string email, CancellationToken cancellationToken = default);
    Task SendPasswordResetLinkAsync(string email, string resetLink, CancellationToken cancellationToken = default);
    Task<OtpVerificationResult> VerifyCodeAsync(string email, string code, CancellationToken cancellationToken = default);
}

public enum OtpVerificationResult
{
    Verified,
    NotFoundOrExpired,
    Invalid,
    AttemptsExceeded
}
