using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.IdentityModel.Tokens;

namespace ApiGateway.Config;

public static class JwtConfiguration
{
    public static IServiceCollection AddAppJwt(this IServiceCollection services, IConfiguration config)
    {
        services
            .AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
            .AddJwtBearer("Bearer", options =>
            {
                options.TokenValidationParameters = new TokenValidationParameters
                {
                    ValidateIssuer = true,
                    ValidateAudience = true,
                    ValidateLifetime = true,
                    ValidateIssuerSigningKey = true,
                    ValidIssuer = config["Jwt:Issuer"],
                    ValidAudience = config["Jwt:Audience"],
                    IssuerSigningKey = new SymmetricSecurityKey(
                        Encoding.UTF8.GetBytes(config["Jwt:SecretKey"]!)),
                    // Default is 5 minutes — when testing short-lived tokens (AccessTokenExpireSeconds <300s),
                    // the token will still be accepted for an additional 5 minutes after expiration.
                    ClockSkew = TimeSpan.Zero,
                };
               options.Events = new JwtBearerEvents
               {
                   OnTokenValidated = context =>
                   {
                       if (!string.Equals(
                           context.Principal?.FindFirst("token_type")?.Value,
                           "access",
                           StringComparison.Ordinal))
                       {
                           context.Fail("Invalid token type.");
                       }

                       return Task.CompletedTask;
                   }
               };

                // Note: Do not use OnChallenge/OnForbidden here because Ocelot
                // handles authentication through its own pipeline, bypassing JWT events.
                // The framework will return raw 401/403 responses, which will then be
                // formatted into ApiResponse JSON by OcelotErrorResponseMiddleware (configured in Program.cs).
            });

        return services;
    }
}
