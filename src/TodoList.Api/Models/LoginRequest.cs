namespace TodoList.Api.Models;

/// <summary>Credentials submitted for authentication.</summary>
public sealed record LoginRequest
{
    /// <summary>The account email address.</summary>
    public string? Email { get; init; }
    /// <summary>The account password.</summary>
    public string? Password { get; init; }
}
