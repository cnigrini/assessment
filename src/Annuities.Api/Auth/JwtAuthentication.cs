using System.Text;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.IdentityModel.Tokens;

namespace Annuities.Api.Auth;

public sealed record JwtSettings(string Issuer, string Audience, string SigningKey)
{
    public SymmetricSecurityKey Key => new(Encoding.UTF8.GetBytes(SigningKey));
}

public static class JwtAuthentication
{
    // For the assessment the API issues its own tokens (see AuthEndpoints). In production the
    // tokens would come from Entra ID, and only the issuer, audience and key settings would change.
    public static IServiceCollection AddJwtAuthentication(this IServiceCollection services, JwtSettings jwt)
    {
        services.AddSingleton(jwt);

        services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme).AddJwtBearer(options =>
        {
            options.MapInboundClaims = false;
            options.TokenValidationParameters = new TokenValidationParameters
            {
                ValidIssuer = jwt.Issuer,
                ValidAudience = jwt.Audience,
                IssuerSigningKey = jwt.Key,
                NameClaimType = "sub",
                RoleClaimType = "role",
            };
        });

        services.AddAuthorizationBuilder()
            .AddPolicy(Policies.Adviser, policy => policy.RequireRole(Roles.Adviser))
            .AddPolicy(Policies.Administrator, policy => policy.RequireRole(Roles.Administrator))
            .AddPolicy(Policies.Reader, policy => policy.RequireRole(Roles.Adviser, Roles.Administrator));

        return services;
    }
}
