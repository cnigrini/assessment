using Annuities.Application.Abstractions;

namespace Annuities.Worker;

// The Worker acts on messages, not on a signed-in user, so its audit entries show "system".
public sealed class SystemUser : ICurrentUser
{
    public string UserId => "system";

    public bool IsAdviser => false;
}
