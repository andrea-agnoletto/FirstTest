using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Threading;
using System.Threading.Tasks;

namespace TodoList.Web.Services;

/// <summary>Attaches the current access token to API requests.</summary>
/// <param name="authentication">The current tab's authentication service.</param>
public sealed class AuthenticationHandler(AuthenticationService authentication) : DelegatingHandler
{
    /// <summary>Sends a request with the current token and handles unauthorized responses.</summary>
    /// <param name="request">The request to send.</param>
    /// <param name="cancellationToken">A token used to cancel the request.</param>
    /// <returns>The API response.</returns>
    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        var token = authentication.AccessToken;
        if (token is not null) request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        var response = await base.SendAsync(request, cancellationToken);
        if (response.StatusCode == HttpStatusCode.Unauthorized) await authentication.HandleUnauthorizedAsync();
        return response;
    }
}
