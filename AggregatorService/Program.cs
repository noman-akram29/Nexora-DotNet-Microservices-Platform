using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.IdentityModel.Tokens;
using AggregatorService.Services;
using AggregatorService.Services.Interfaces;
using System.Text;
using CommonService.Extensions;
using CommonService.Filters;

var builder = WebApplication.CreateBuilder(args);
builder.Host.UseNexoraLogging("AggregatorService");

builder.Services.AddCommonApiServices();
builder.Services.AddHttpClient();
builder.Services.AddScoped<IProfileAggregatorService, ProfileAggregatorService>();
builder.Services.AddScoped<IProductPageAggregatorService, ProductPageAggregatorService>();
builder.Services.AddScoped<IAccountPageAggregatorService, AccountPageAggregatorService>();
builder.Services.AddScoped<IRolePageAggregatorService, RolePageAggregatorService>();

// Redis Cache (use ICacheService in RequiresPermissionFilter)
// The instance name must match AuthService to read the correct "perm:{email}" key.
builder.Services.AddCommonRedisCache(builder.Configuration, "MicroserviceShop_Auth_");
builder.Services.AddPermissionCache(builder.Configuration);

// Controllers + Filters
builder.Services.AddControllers(options =>
{
    options.Filters.Add<RequiresPermissionFilter>();
});
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen();

var secretKey = builder.Configuration["Jwt:SecretKey"];
var issuer = builder.Configuration["Jwt:Issuer"];
var audience = builder.Configuration["Jwt:Audience"];

if (string.IsNullOrWhiteSpace(secretKey))
    throw new InvalidOperationException("JWT signing key is not configured.");

if (string.IsNullOrWhiteSpace(issuer))
    throw new InvalidOperationException("JWT issuer is not configured.");

if (string.IsNullOrWhiteSpace(audience))
    throw new InvalidOperationException("JWT audience is not configured.");

var key = Encoding.UTF8.GetBytes(secretKey);

builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(options =>
    {
        options.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuerSigningKey = true,
            IssuerSigningKey = new SymmetricSecurityKey(key),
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

// Health checks: /health/live and /health/ready (Redis only degrades)
builder.Services.AddCommonHealthChecks()
    .AddRedisReadiness();

// Metrics: GET /metrics in Prometheus format (scraped by Prometheus over the private network)
builder.Services.AddCommonObservability("AggregatorService");

var app = builder.Build();

// Serve /metrics before authentication; it is never routed through the gateway or edge.
app.UseCommonMetrics();

if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}

app.UseCommonErrorHandling("AggregatorService");
app.UseAuthentication();
app.UseAuthorization();

app.MapCommonHealthChecks();
app.MapControllers();
app.Run();
