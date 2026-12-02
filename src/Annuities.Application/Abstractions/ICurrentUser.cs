namespace Annuities.Application.Abstractions;

// The signed-in user, taken from the JWT.
public interface ICurrentUser
{
    string UserId { get; }

    bool IsAdviser { get; }
}
