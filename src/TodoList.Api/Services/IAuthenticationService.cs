using System.Threading;
using System.Threading.Tasks;

namespace TodoList.Api.Services;

public interface IAuthenticationService
{
    Task<bool> AuthenticateAsync(string email, string password, CancellationToken cancellationToken);
}
