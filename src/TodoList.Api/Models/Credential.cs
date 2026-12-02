namespace TodoList.Api.Models;

/// <summary>A credential stored in the local credential file.</summary>
public sealed class Credential
{
    /// <summary>Gets or sets the account email address.</summary>
    public string Email { get; set; } = string.Empty;
    /// <summary>Gets or sets the hashed account password.</summary>
    public string PasswordHash { get; set; } = string.Empty;
}
