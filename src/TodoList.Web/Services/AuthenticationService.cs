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
public sealed class AuthenticationService(IJSRuntime js, NavigationManager navigation, IConfiguration configuration) : IDisposable
{
    private const string StorageKey = "todo-auth";
    private Session? _session;
    private CancellationTokenSource? _expiry;
    public event Action? Changed;
    public bool IsAuthenticated => _session is not null && _session.ExpiresAt > DateTimeOffset.UtcNow;
    public string? AccessToken => IsAuthenticated ? _session!.AccessToken : null;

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

    public async Task HandleUnauthorizedAsync()
    {
        await SignOutAsync();
        var path = "/" + navigation.ToBaseRelativePath(navigation.Uri);
        if (!path.StartsWith("/login", StringComparison.OrdinalIgnoreCase))
            navigation.NavigateTo("/login?returnUrl=" + Uri.EscapeDataString(path), replace: true);
    }

    private void ScheduleExpiry()
    {
        _expiry?.Cancel();
        _expiry?.Dispose();
        _expiry = new CancellationTokenSource();
        _ = ExpireAsync(_session!.ExpiresAt - DateTimeOffset.UtcNow, _expiry.Token);
    }

    private async Task ExpireAsync(TimeSpan delay, CancellationToken cancellationToken)
    {
        try
        {
            if (delay > TimeSpan.Zero) await Task.Delay(delay, cancellationToken);
            if (!cancellationToken.IsCancellationRequested) await HandleUnauthorizedAsync();
        }
        catch (OperationCanceledException) { }
    }

    public void Dispose() { _expiry?.Cancel(); _expiry?.Dispose(); }
    private sealed record Session(string AccessToken, DateTimeOffset ExpiresAt);
    private sealed record TokenResponse(string AccessToken, long ExpiresIn);
}
