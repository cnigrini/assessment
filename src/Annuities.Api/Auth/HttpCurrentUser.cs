using Annuities.Application.Abstractions;

namespace Annuities.Api.Auth;

// The signed-in user, read from the validated JWT on the current request.
public sealed class HttpCurrentUser(IHttpContextAccessor httpContextAccessor) : ICurrentUser
{
    public string UserId => httpContextAccessor.HttpContext?.User.Identity?.Name ?? "";

    public bool IsAdviser => httpContextAccessor.HttpContext?.User.IsInRole(Roles.Adviser) ?? false;
}
