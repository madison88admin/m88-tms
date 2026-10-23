using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.Extensions.Options;
using SupervisorValidation.Models;

namespace SupervisorValidation.Services;

public sealed class SupabaseAuthService(HttpClient http, IOptions<SupabaseOptions> options) : ISupabaseAuthService
{
    private readonly SupabaseOptions _settings = options.Value;

    public async Task<bool> AccountExistsAsync(string email, CancellationToken cancellationToken = default)
    {
        EnsureConfigured();
        EnsureServiceRoleConfigured();
        const int pageSize = 1000;
        var requestedEmail = email.Trim();

        for (var page = 1; ; page++)
        {
            using var request = new HttpRequestMessage(
                HttpMethod.Get,
                new Uri(new Uri(_settings.Url.TrimEnd('/') + "/"), $"auth/v1/admin/users?page={page}&per_page={pageSize}"));
            AddHeaders(request, _settings.ServiceRoleKey);
            using var response = await http.SendAsync(request, cancellationToken);
            await EnsureSuccessAsync(response, cancellationToken);
            using var json = await JsonDocument.ParseAsync(
                await response.Content.ReadAsStreamAsync(cancellationToken),
                cancellationToken: cancellationToken);

            var users = json.RootElement.ValueKind == JsonValueKind.Array
                ? json.RootElement
                : json.RootElement.TryGetProperty("users", out var userList) && userList.ValueKind == JsonValueKind.Array
                    ? userList
                    : throw new InvalidOperationException("Supabase returned an unexpected user-list response.");

            foreach (var user in users.EnumerateArray())
            {
                if (user.TryGetProperty("email", out var accountEmail)
                    && string.Equals(accountEmail.GetString(), requestedEmail, StringComparison.OrdinalIgnoreCase))
                    return true;
            }

            if (users.GetArrayLength() < pageSize)
                return false;
        }
    }

    public async Task<IReadOnlyDictionary<Guid, string>> GetEmailsByUserIdsAsync(
        IReadOnlyCollection<Guid> userIds,
        CancellationToken cancellationToken = default)
    {
        EnsureConfigured();
        EnsureServiceRoleConfigured();
        var emails = new Dictionary<Guid, string>();
        var remainingIds = userIds.ToHashSet();
        if (remainingIds.Count == 0) return emails;

        const int pageSize = 1000;
        for (var page = 1; ; page++)
        {
            using var request = new HttpRequestMessage(
                HttpMethod.Get,
                new Uri(new Uri(_settings.Url.TrimEnd('/') + "/"), $"auth/v1/admin/users?page={page}&per_page={pageSize}"));
            AddHeaders(request, _settings.ServiceRoleKey);
            using var response = await http.SendAsync(request, cancellationToken);
            await EnsureSuccessAsync(response, cancellationToken);
            using var json = await JsonDocument.ParseAsync(
                await response.Content.ReadAsStreamAsync(cancellationToken),
                cancellationToken: cancellationToken);
            var users = json.RootElement.ValueKind == JsonValueKind.Array
                ? json.RootElement
                : json.RootElement.TryGetProperty("users", out var userList) && userList.ValueKind == JsonValueKind.Array
                    ? userList
                    : throw new InvalidOperationException("Supabase returned an unexpected user-list response.");
            foreach (var user in users.EnumerateArray())
            {
                if (!user.TryGetProperty("id", out var userIdValue)
                    || !Guid.TryParse(userIdValue.GetString(), out var userId)
                    || !remainingIds.Contains(userId)
                    || !user.TryGetProperty("email", out var emailValue)
                    || string.IsNullOrWhiteSpace(emailValue.GetString()))
                    continue;
                emails[userId] = emailValue.GetString()!;
                remainingIds.Remove(userId);
            }

            if (remainingIds.Count == 0) return emails;
            if (users.GetArrayLength() < pageSize)
                throw new InvalidOperationException("Supabase could not resolve the registered email for every employee form owner.");
        }
    }

    public async Task CreateAccountAsync(string email, string password, string role, string department, CancellationToken cancellationToken = default)
    {
        EnsureConfigured();
        EnsureServiceRoleConfigured();

        if (role is not ("Employee" or "Supervisor" or "Manager"))
            throw new ArgumentException("Choose Employee, Supervisor, or Manager.", nameof(role));
        if (!ValidationFormViewModel.DepartmentRoles.ContainsKey(department))
            throw new ArgumentException("Choose a valid department.", nameof(department));

        using var request = CreateRequest(HttpMethod.Post, "/auth/v1/admin/users", new
        {
            email,
            password,
            email_confirm = true,
            app_metadata = new { account_type = role },
            user_metadata = new { department }
        }, _settings.ServiceRoleKey);
        using var response = await http.SendAsync(request, cancellationToken);
        await EnsureSuccessAsync(response, cancellationToken);
    }

    public async Task<SupabaseUserSession> SignInWithPasswordAsync(string email, string password, CancellationToken cancellationToken = default)
    {
        using var response = await Request(HttpMethod.Post, "/auth/v1/token?grant_type=password", new { email, password }, cancellationToken);
        await EnsureSuccessAsync(response, cancellationToken);
        using var json = await JsonDocument.ParseAsync(await response.Content.ReadAsStreamAsync(cancellationToken), cancellationToken: cancellationToken);
        var root = json.RootElement;
        var user = root.GetProperty("user");
        var accountType = user.TryGetProperty("app_metadata", out var appMetadata)
            && appMetadata.TryGetProperty("account_type", out var accountTypeValue)
            && accountTypeValue.ValueKind == JsonValueKind.String
            && accountTypeValue.GetString() is "Employee" or "Supervisor" or "Manager"
                ? accountTypeValue.GetString()!
                : "Supervisor";
        var department = appMetadata.ValueKind == JsonValueKind.Object
            && appMetadata.TryGetProperty("department", out var departmentValue)
            && departmentValue.ValueKind == JsonValueKind.String
            && departmentValue.GetString() is { } configuredDepartment
            && ValidationFormViewModel.DepartmentRoles.ContainsKey(configuredDepartment)
                ? configuredDepartment
                : string.Empty;
        var profileDepartment = user.TryGetProperty("user_metadata", out var userMetadata)
            && userMetadata.ValueKind == JsonValueKind.Object
            && userMetadata.TryGetProperty("department", out var profileDepartmentValue)
            && profileDepartmentValue.ValueKind == JsonValueKind.String
            && profileDepartmentValue.GetString() is { } selectedDepartment
            && ValidationFormViewModel.DepartmentRoles.ContainsKey(selectedDepartment)
                ? selectedDepartment
                : string.Empty;
        return new SupabaseUserSession(
            user.GetProperty("id").GetGuid(),
            user.GetProperty("email").GetString() ?? email,
            root.GetProperty("access_token").GetString() ?? throw new InvalidOperationException("Supabase did not return an access token."),
            accountType,
            department,
            profileDepartment);
    }

    public async Task<string> GeneratePasswordRecoveryLinkAsync(
        string email,
        string redirectTo,
        CancellationToken cancellationToken = default)
    {
        EnsureConfigured();
        EnsureServiceRoleConfigured();
        var path = $"/auth/v1/admin/generate_link?redirect_to={Uri.EscapeDataString(redirectTo)}";
        using var request = CreateRequest(
            HttpMethod.Post,
            path,
            new { type = "recovery", email, redirect_to = redirectTo },
            _settings.ServiceRoleKey);
        using var response = await http.SendAsync(request, cancellationToken);
        await EnsureSuccessAsync(response, cancellationToken);

        using var json = await JsonDocument.ParseAsync(
            await response.Content.ReadAsStreamAsync(cancellationToken),
            cancellationToken: cancellationToken);
        if (!json.RootElement.TryGetProperty("action_link", out var actionLink)
            || actionLink.ValueKind != JsonValueKind.String
            || !Uri.TryCreate(actionLink.GetString(), UriKind.Absolute, out var linkUri)
            || linkUri.Scheme != Uri.UriSchemeHttps)
        {
            throw new InvalidOperationException("Supabase did not return a valid HTTPS password recovery link.");
        }

        var linkBuilder = new UriBuilder(linkUri);
        var query = Microsoft.AspNetCore.WebUtilities.QueryHelpers.ParseQuery(linkUri.Query);
        var queryParts = query
            .Where(parameter => !string.Equals(parameter.Key, "redirect_to", StringComparison.OrdinalIgnoreCase))
            .SelectMany(parameter => parameter.Value.Select(value =>
                $"{Uri.EscapeDataString(parameter.Key)}={Uri.EscapeDataString(value ?? string.Empty)}"))
            .Append($"redirect_to={Uri.EscapeDataString(redirectTo)}");
        linkBuilder.Query = string.Join("&", queryParts);
        return linkBuilder.Uri.AbsoluteUri;
    }

    public async Task ResetPasswordAsync(string tokenHash, string password, CancellationToken cancellationToken = default)
    {
        using var verificationResponse = await Request(
            HttpMethod.Post,
            "/auth/v1/verify",
            new { token_hash = tokenHash, type = "recovery" },
            cancellationToken);
        try
        {
            await EnsureSuccessAsync(verificationResponse, cancellationToken);
        }
        catch (SupabaseAuthException exception) when (exception.StatusCode is
            System.Net.HttpStatusCode.BadRequest or
            System.Net.HttpStatusCode.Unauthorized or
            System.Net.HttpStatusCode.Forbidden or
            System.Net.HttpStatusCode.UnprocessableEntity)
        {
            throw new SupabaseRecoveryTokenException(exception.StatusCode, exception);
        }

        using var json = await JsonDocument.ParseAsync(
            await verificationResponse.Content.ReadAsStreamAsync(cancellationToken),
            cancellationToken: cancellationToken);
        var accessToken = json.RootElement.TryGetProperty("access_token", out var token)
            ? token.GetString()
            : null;
        if (string.IsNullOrWhiteSpace(accessToken))
            throw new InvalidOperationException("Supabase did not return a recovery access token.");

        await UpdatePasswordAsync(accessToken, password, cancellationToken);
    }

    public async Task ResetPasswordWithAccessTokenAsync(string accessToken, string password, CancellationToken cancellationToken = default)
    {
        EnsureConfigured();
        if (string.IsNullOrWhiteSpace(accessToken) || accessToken.Length > 4096)
            throw new ArgumentException("A valid recovery access token is required.", nameof(accessToken));

        await UpdatePasswordAsync(accessToken, password, cancellationToken);
    }

    private async Task UpdatePasswordAsync(string accessToken, string password, CancellationToken cancellationToken)
    {
        using var request = CreateRequest(HttpMethod.Put, "/auth/v1/user", new { password }, _settings.AnonKey);
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);
        using var response = await http.SendAsync(request, cancellationToken);
        await EnsureSuccessAsync(response, cancellationToken);

        using var json = await JsonDocument.ParseAsync(
            await response.Content.ReadAsStreamAsync(cancellationToken),
            cancellationToken: cancellationToken);
        var root = json.RootElement;
        if (!root.TryGetProperty("id", out var idValue)
            || idValue.ValueKind != JsonValueKind.String
            || !Guid.TryParse(idValue.GetString(), out var updatedUserId)
            || !root.TryGetProperty("email", out var emailValue)
            || emailValue.ValueKind != JsonValueKind.String
            || string.IsNullOrWhiteSpace(emailValue.GetString()))
        {
            throw new SupabasePasswordVerificationException("Supabase did not return the updated user's identity.");
        }

        SupabaseUserSession verifiedSession;
        try
        {
            verifiedSession = await SignInWithPasswordAsync(emailValue.GetString()!, password, cancellationToken);
        }
        catch (SupabaseAuthException exception)
        {
            throw new SupabasePasswordVerificationException(
                "Supabase accepted the password update, but sign-in with the new password failed.",
                exception);
        }

        if (verifiedSession.UserId != updatedUserId)
            throw new SupabasePasswordVerificationException(
                "The updated password was verified for a different Supabase user.");
    }

    private async Task<HttpResponseMessage> Request(HttpMethod method, string path, object body, CancellationToken cancellationToken)
    {
        EnsureConfigured();
        using var request = CreateRequest(method, path, body, _settings.AnonKey);
        return await http.SendAsync(request, cancellationToken);
    }

    private HttpRequestMessage CreateRequest(HttpMethod method, string path, object body, string apiKey)
    {
        var request = new HttpRequestMessage(method, new Uri(new Uri(_settings.Url.TrimEnd('/') + "/"), path.TrimStart('/')))
        {
            Content = JsonContent.Create(body)
        };
        AddHeaders(request, apiKey);
        return request;
    }

    private static void AddHeaders(HttpRequestMessage request, string apiKey)
    {
        request.Headers.Add("apikey", apiKey);
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", apiKey);
        request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
    }

    private void EnsureServiceRoleConfigured()
    {
        if (string.IsNullOrWhiteSpace(_settings.ServiceRoleKey))
            throw new InvalidOperationException("Supabase account lookup is not configured. Set Supabase:ServiceRoleKey in user secrets or environment variables.");
    }

    private void EnsureConfigured()
    {
        if (!Uri.TryCreate(_settings.Url, UriKind.Absolute, out _) || string.IsNullOrWhiteSpace(_settings.AnonKey))
            throw new InvalidOperationException("Supabase is not configured. Set Supabase:Url and Supabase:AnonKey in user secrets or environment variables.");

        if (string.Equals(new Uri(_settings.Url).Host, "supabase.com", StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("Supabase:Url must be the project's API URL (https://<project-ref>.supabase.co), not the Supabase dashboard URL.");
    }

    private static async Task EnsureSuccessAsync(HttpResponseMessage response, CancellationToken cancellationToken)
    {
        if (response.IsSuccessStatusCode) return;

        var body = await response.Content.ReadAsStringAsync(cancellationToken);
        var message = "Supabase rejected the request.";
        try
        {
            using var json = JsonDocument.Parse(body);
            var root = json.RootElement;
            foreach (var name in new[] { "message", "msg", "error_description", "error" })
            {
                if (root.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String && !string.IsNullOrWhiteSpace(value.GetString()))
                {
                    message = value.GetString()!;
                    break;
                }
            }
        }
        catch (JsonException)
        {
            // Keep the generic message if the provider did not return JSON.
        }

        throw new SupabaseAuthException(message, response.StatusCode);
    }
}
