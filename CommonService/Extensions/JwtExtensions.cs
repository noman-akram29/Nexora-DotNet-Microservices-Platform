using System.Text;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.IdentityModel.Tokens;

namespace CommonService.Extensions;

public static class JwtExtensions
{
    public static IServiceCollection AddCommonJwtAuthentication(this IServiceCollection services, IConfiguration config)
    {
        services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
            .AddJwtBearer(options =>
            {
                var secretKey = config["Jwt:SecretKey"];
                var issuer = config["Jwt:Issuer"];
                var audience = config["Jwt:Audience"];

                if (string.IsNullOrWhiteSpace(secretKey))
                    throw new InvalidOperationException("JWT signing key is not configured.");

                if (string.IsNullOrWhiteSpace(issuer))
                    throw new InvalidOperationException("JWT issuer is not configured.");

                if (string.IsNullOrWhiteSpace(audience))
                    throw new InvalidOperationException("JWT audience is not configured.");

                options.TokenValidationParameters = new TokenValidationParameters
                {
                    ValidateIssuerSigningKey = true,
                    IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(secretKey)),
                    
                    // The Gateway handles the authentication of this structure, allowing the Microservice to reduce its load
                    ValidateIssuer = true,
                    ValidIssuer = issuer,
                    ValidateAudience = true,
                    ValidAudience = audience,

                    ClockSkew = TimeSpan.Zero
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
            });

        return services;
    }
}
