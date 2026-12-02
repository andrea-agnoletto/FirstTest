using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Identity;
using TodoList.Api.Models;

namespace TodoList.Api.Services;

/// <summary>Verifies passwords against the credential file in the content root.</summary>
public sealed class JsonAuthenticationService : IAuthenticationService
{
    private readonly string _filePath;
    private readonly PasswordHasher<Credential> _hasher = new();
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    /// <summary>Initializes an authentication service using the content root's credential file.</summary>
    /// <param name="environment">The hosting environment used to locate the content root.</param>
    public JsonAuthenticationService(IWebHostEnvironment environment) =>
        _filePath = Path.Combine(environment.ContentRootPath, "Data", "credential.json");

    /// <summary>Verifies a password against the matching credential in the JSON file.</summary>
    /// <param name="email">The account email address, compared without regard to case or surrounding whitespace.</param>
    /// <param name="password">The password to verify.</param>
    /// <param name="cancellationToken">A token used to cancel the file read.</param>
    /// <returns><see langword="true"/> if the credentials are valid; otherwise, <see langword="false"/>.</returns>
    /// <exception cref="InvalidDataException">The credential data or a matching password hash is invalid.</exception>
    public async Task<bool> AuthenticateAsync(string email, string password, CancellationToken cancellationToken)
    {
        await using var stream = File.OpenRead(_filePath);
        var credentials = await JsonSerializer.DeserializeAsync<List<Credential>>(stream, JsonOptions, cancellationToken)
            ?? throw new InvalidDataException("The credential file must contain an array.");
        Credential? match = null;
        foreach (var credential in credentials)
        {
            if (credential is null || string.IsNullOrWhiteSpace(credential.Email) || string.IsNullOrWhiteSpace(credential.PasswordHash))
                throw new InvalidDataException("The credential file contains an invalid entry.");
            if (string.Equals(credential.Email.Trim(), email.Trim(), StringComparison.OrdinalIgnoreCase))
            {
                if (match is not null) throw new InvalidDataException("The credential file contains duplicate emails.");
                match = credential;
            }
        }
        if (match is null) return false;
        try
        {
            return _hasher.VerifyHashedPassword(match, match.PasswordHash, password) != PasswordVerificationResult.Failed;
        }
        catch (FormatException exception)
        {
            throw new InvalidDataException("The credential file contains an invalid password hash.", exception);
        }
    }
}
