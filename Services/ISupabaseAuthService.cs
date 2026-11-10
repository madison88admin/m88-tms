using SupervisorValidation.Models;

namespace SupervisorValidation.Services;

public interface ISupabaseAuthService
{
    Task<bool> AccountExistsAsync(string email, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<SupabaseAccountRecord>> ListAccountsAsync(CancellationToken cancellationToken = default);
    Task<string> EnsureAdministratorAsync(string email, string password, CancellationToken cancellationToken = default);
    Task<IReadOnlyDictionary<Guid, string>> GetEmailsByUserIdsAsync(IReadOnlyCollection<Guid> userIds, CancellationToken cancellationToken = default);
    Task<Guid> CreateAccountAsync(string email, string password, string role, string department, CancellationToken cancellationToken = default);
    Task<SupabaseUserSession> SignInWithPasswordAsync(string email, string password, CancellationToken cancellationToken = default);
    Task<string> GeneratePasswordRecoveryAccessTokenAsync(string email, CancellationToken cancellationToken = default);
    Task ResetPasswordWithAccessTokenAsync(string accessToken, string password, CancellationToken cancellationToken = default);
}

public sealed record SupabaseUserSession(
    Guid UserId,
    string Email,
    string AccessToken,
    string AccountType,
    string Department,
    string ProfileDepartment);

public sealed class SupabaseAuthException(string message, System.Net.HttpStatusCode statusCode)
    : HttpRequestException(message, null, statusCode);

public sealed class SupabasePasswordVerificationException(string message, Exception? innerException = null)
    : Exception(message, innerException)
{
}
