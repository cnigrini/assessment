using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;

namespace Annuities.Api.Auth;

public sealed record DemoUser(string UserName, string Password, string Role);

public sealed record TokenRequest(string UserName, string Password);

public sealed record TokenResponse(string AccessToken, DateTime ExpiresAt);

public static class AuthEndpoints
{
    // Issues a token for one of the demo users in configuration. This stands in for an identity provider.
    public static void MapAuthEndpoints(this WebApplication app)
    {
        app.MapPost("/auth/token", (TokenRequest request, JwtSettings jwt, IConfiguration configuration) =>
        {
            var users = configuration.GetSection("DemoUsers").Get<List<DemoUser>>() ?? [];
            var user = users.SingleOrDefault(candidate => candidate.UserName == request.UserName && candidate.Password == request.Password);
            if (user is null)
            {
                return Results.Unauthorized();
            }

            var expiresAt = DateTime.UtcNow.AddHours(1);
            var token = new JsonWebTokenHandler().CreateToken(new SecurityTokenDescriptor
            {
                Issuer = jwt.Issuer,
                Audience = jwt.Audience,
                Expires = expiresAt,
                Claims = new Dictionary<string, object> { ["sub"] = user.UserName, ["role"] = user.Role },
                SigningCredentials = new SigningCredentials(jwt.Key, SecurityAlgorithms.HmacSha256),
            });

            return Results.Ok(new TokenResponse(token, expiresAt));
        });
    }
}
