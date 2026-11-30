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
    public static async Task<IResult> LoginAsync(LoginRequest request, IAuthenticationService authentication, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(request.Email) || string.IsNullOrWhiteSpace(request.Password))
            return Results.BadRequest();
        if (!await authentication.AuthenticateAsync(request.Email, request.Password, ct)) return Results.Unauthorized();
        var identity = new ClaimsIdentity([new Claim(ClaimTypes.Name, request.Email.Trim())], BearerTokenDefaults.AuthenticationScheme);
        return Results.SignIn(new ClaimsPrincipal(identity), authenticationScheme: BearerTokenDefaults.AuthenticationScheme);
    }
}
