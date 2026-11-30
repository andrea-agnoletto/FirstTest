namespace TodoList.Api.Models;

/// <summary>A credential stored in the local credential file.</summary>
public sealed class Credential
{
    public string Email { get; set; } = string.Empty;
    public string PasswordHash { get; set; } = string.Empty;
}
