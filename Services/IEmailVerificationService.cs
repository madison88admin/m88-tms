namespace SupervisorValidation.Services;

public interface IEmailVerificationService
{
    Task SendCodeAsync(string email, CancellationToken cancellationToken = default);
    Task<OtpVerificationResult> VerifyCodeAsync(string email, string code, CancellationToken cancellationToken = default);
    Task SendPasswordResetCodeAsync(string email, CancellationToken cancellationToken = default);
    Task<(OtpVerificationResult Result, string? ResetTicket)> VerifyPasswordResetCodeAsync(string email, string code, CancellationToken cancellationToken = default);
    bool SetPasswordResetAccessToken(string resetTicket, string accessToken);
    bool HasValidPasswordResetTicket(string? resetTicket);
    string? ConsumePasswordResetAccessToken(string? resetTicket);
    void RemovePasswordResetTicket(string? resetTicket);
}

public enum OtpVerificationResult
{
    Verified,
    NotFoundOrExpired,
    Invalid,
    AttemptsExceeded
}
