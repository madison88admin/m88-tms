namespace SupervisorValidation.Services;

public interface ISupabaseAuthService
{
    Task<bool> AccountExistsAsync(string email, CancellationToken cancellationToken = default);
    Task CreateAccountAsync(string email, string password, string role, CancellationToken cancellationToken = default);
    Task<SupabaseUserSession> SignInWithPasswordAsync(string email, string password, CancellationToken cancellationToken = default);
}

public sealed record SupabaseUserSession(Guid UserId, string Email, string AccessToken, string AccountType);

public sealed class SupabaseAuthException(string message, System.Net.HttpStatusCode statusCode)
    : HttpRequestException(message, null, statusCode);
