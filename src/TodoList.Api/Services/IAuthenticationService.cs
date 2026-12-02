using System.Threading;
using System.Threading.Tasks;

namespace TodoList.Api.Services;

/// <summary>Defines credential verification for account authentication.</summary>
public interface IAuthenticationService
{
    /// <summary>Verifies an account's credentials.</summary>
    /// <param name="email">The account email address.</param>
    /// <param name="password">The password to verify.</param>
    /// <param name="cancellationToken">A token used to cancel the operation.</param>
    /// <returns><see langword="true"/> if the credentials are valid; otherwise, <see langword="false"/>.</returns>
    Task<bool> AuthenticateAsync(string email, string password, CancellationToken cancellationToken);
}
