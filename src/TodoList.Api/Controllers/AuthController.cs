using System.Security.Claims;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Authentication.BearerToken;
using Microsoft.AspNetCore.Http;
using TodoList.Api.Models;
using TodoList.Api.Services;

namespace TodoList.Api.Controllers;

/// <summary>Handles credential verification and token issuance.</summary>
public static class AuthController
{
    /// <summary>Validates credentials and signs in with a bearer token.</summary>
    /// <param name="request">The submitted credentials.</param>
    /// <param name="authentication">The service used to verify credentials.</param>
    /// <param name="ct">A token used to cancel credential verification.</param>
    /// <returns>A sign-in result, or a bad request or unauthorized result for invalid credentials.</returns>
    public static async Task<IResult> LoginAsync(LoginRequest request, IAuthenticationService authentication, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(request.Email) || string.IsNullOrWhiteSpace(request.Password))
            return Results.BadRequest();
        if (!await authentication.AuthenticateAsync(request.Email, request.Password, ct)) return Results.Unauthorized();
        var identity = new ClaimsIdentity([new Claim(ClaimTypes.Name, request.Email.Trim())], BearerTokenDefaults.AuthenticationScheme);
        return Results.SignIn(new ClaimsPrincipal(identity), authenticationScheme: BearerTokenDefaults.AuthenticationScheme);
    }
}
