using System;
using System.Net;
using System.Net.Http;
using System.Net.Http.Json;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.Configuration;
using Microsoft.JSInterop;

namespace TodoList.Web.Services;

/// <summary>Manages the current tab's authenticated session.</summary>
/// <param name="js">The JavaScript runtime used to access session storage.</param>
/// <param name="navigation">The navigation manager used to redirect after authorization failures.</param>
/// <param name="configuration">The configuration containing the API base URL.</param>
public sealed class AuthenticationService(IJSRuntime js, NavigationManager navigation, IConfiguration configuration) : IDisposable
{
    private const string StorageKey = "todo-auth";
    private Session? _session;
    private CancellationTokenSource? _expiry;
    /// <summary>Occurs when the authentication state changes.</summary>
    public event Action? Changed;
    /// <summary>Gets whether the current session has not expired.</summary>
    public bool IsAuthenticated => _session is not null && _session.ExpiresAt > DateTimeOffset.UtcNow;
    /// <summary>Gets the current access token, or <see langword="null"/> when not authenticated.</summary>
    public string? AccessToken => IsAuthenticated ? _session!.AccessToken : null;

    /// <summary>Restores a valid session from tab storage or signs out.</summary>
    public async Task InitializeAsync()
    {
        string? stored;
        try { stored = await js.InvokeAsync<string?>("sessionStorage.getItem", StorageKey); }
        catch (JSException) { stored = null; }
        if (stored is not null)
        {
            try { _session = JsonSerializer.Deserialize<Session>(stored); }
            catch (JsonException) { _session = null; }
        }
        if (IsAuthenticated && !string.IsNullOrWhiteSpace(_session!.AccessToken)) ScheduleExpiry();
        else await SignOutAsync();
    }

    /// <summary>Authenticates with the API and stores the returned session in the current tab.</summary>
    /// <param name="email">The account email address.</param>
    /// <param name="password">The account password.</param>
    /// <returns><see langword="true"/> if sign-in succeeds, or <see langword="false"/> if credentials are rejected.</returns>
    public async Task<bool> SignInAsync(string email, string password)
    {
        using var client = new HttpClient { BaseAddress = new Uri(configuration["ApiBaseUrl"] ?? "https://localhost:7001/") };
        using var response = await client.PostAsJsonAsync("api/auth/login", new { email, password });
        if (response.StatusCode == HttpStatusCode.Unauthorized) return false;
        response.EnsureSuccessStatusCode();
        var token = await response.Content.ReadFromJsonAsync<TokenResponse>() ?? throw new InvalidOperationException("Missing login response.");
        if (string.IsNullOrWhiteSpace(token.AccessToken) || token.ExpiresIn <= 0) throw new InvalidOperationException("Invalid login response.");
        _session = new Session(token.AccessToken, DateTimeOffset.UtcNow.AddSeconds(token.ExpiresIn));
        try { await js.InvokeVoidAsync("sessionStorage.setItem", StorageKey, JsonSerializer.Serialize(_session)); }
        catch (JSException) { _session = null; throw; }
        ScheduleExpiry();
        Changed?.Invoke();
        return true;
    }

    /// <summary>Clears the current session and notifies listeners.</summary>
    public async Task SignOutAsync()
    {
        _expiry?.Cancel();
        _expiry?.Dispose();
        _expiry = null;
        _session = null;
        try { await js.InvokeVoidAsync("sessionStorage.removeItem", StorageKey); }
        catch (JSException) { }
        Changed?.Invoke();
    }

    /// <summary>Signs out and redirects to login unless already on a login path.</summary>
    public async Task HandleUnauthorizedAsync()
    {
        await SignOutAsync();
        var path = "/" + navigation.ToBaseRelativePath(navigation.Uri);
        if (!path.StartsWith("/login", StringComparison.OrdinalIgnoreCase))
            navigation.NavigateTo("/login?returnUrl=" + Uri.EscapeDataString(path), replace: true);
    }

    /// <summary>Schedules sign-out when the current session expires.</summary>
    private void ScheduleExpiry()
    {
        _expiry?.Cancel();
        _expiry?.Dispose();
        _expiry = new CancellationTokenSource();
        _ = ExpireAsync(_session!.ExpiresAt - DateTimeOffset.UtcNow, _expiry.Token);
    }

    /// <summary>Waits for the session to expire and handles the expired session.</summary>
    /// <param name="delay">The time remaining before expiry.</param>
    /// <param name="cancellationToken">A token used to cancel the expiry timer.</param>
    private async Task ExpireAsync(TimeSpan delay, CancellationToken cancellationToken)
    {
        try
        {
            if (delay > TimeSpan.Zero) await Task.Delay(delay, cancellationToken);
            if (!cancellationToken.IsCancellationRequested) await HandleUnauthorizedAsync();
        }
        catch (OperationCanceledException) { }
    }

    /// <summary>Cancels and disposes the expiry timer.</summary>
    public void Dispose() { _expiry?.Cancel(); _expiry?.Dispose(); }
    /// <summary>Represents a token and its absolute expiration time.</summary>
    /// <param name="AccessToken">The API access token.</param>
    /// <param name="ExpiresAt">The token's expiration time.</param>
    private sealed record Session(string AccessToken, DateTimeOffset ExpiresAt);
    /// <summary>Represents the token returned by the login endpoint.</summary>
    /// <param name="AccessToken">The API access token.</param>
    /// <param name="ExpiresIn">The token lifetime in seconds.</param>
    private sealed record TokenResponse(string AccessToken, long ExpiresIn);
}
