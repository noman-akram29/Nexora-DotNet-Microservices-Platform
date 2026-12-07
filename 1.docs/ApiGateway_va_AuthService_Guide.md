# Guide: API Gateway & AuthService in Microservices

> **For Beginners — An Explanation from START to FINISH**

---

## 1. Why Do You Need an API Gateway?

### Problems without a Gateway:

```
Frontend Angular
    │
    ├─── call http://localhost:5121  → OrderService
    ├─── call http://localhost:5122  → CustomerService
    ├─── call http://localhost:5123  → ProductService
    └─── call http://localhost:5124  → AuthService
```

**Consequences:**

- The frontend has to know the addresses of **ALL** services
- CORS must be configured in each service
- Tokens must be validated in each service individually
- If the port or URL changes, the frontend must be updated

### Solution with an API Gateway:

```
Frontend Angular
    │
    └─── call http://localhost:5000  → API Gateway (1 unique address)
                                            │
                                            ├─→  OrderService:5121
                                            ├─→  CustomerService:5122
                                            ├─→  ProductService:5123
                                            └─→  AuthService:5124
```

**Benefits:**

- The frontend only needs to know **1 unique address**
- CORS, authentication, and rate limiting are handled **in one place**
- Services can freely change addresses; the Gateway handles routing

---

## 2. Setting Up an API Gateway with YARP (Yet Another Reverse Proxy)

Ocelot is the most popular Gateway library in the .NET Microservices ecosystem and is configured through a separate JSON file.

### Step 1: Create a New Project

```bash
# Create an empty Web API project
dotnet new web -n ApiGateway
cd ApiGateway

# Install the Ocelot package
dotnet add package Ocelot
```

### Step 2: Create the `ocelot.json` File

Ocelot uses a **separate configuration file** named `ocelot.json` (it is not combined into `appsettings.json`).

```json
{
  "Routes": [
    {
      "UpstreamPathTemplate": "/api/auth/{everything}",
      "UpstreamHttpMethod": ["GET", "POST", "PUT", "DELETE", "PATCH"],
      "DownstreamPathTemplate": "/api/auth/{everything}",
      "DownstreamScheme": "http",
      "DownstreamHostAndPorts": [{ "Host": "localhost", "Port": 5124 }],
      "AuthenticationOptions": {
        "AuthenticationProviderKey": ""
      }
    },
    {
      "UpstreamPathTemplate": "/api/orders/{everything}",
      "UpstreamHttpMethod": ["GET", "POST", "PUT", "DELETE", "PATCH"],
      "DownstreamPathTemplate": "/api/orders/{everything}",
      "DownstreamScheme": "http",
      "DownstreamHostAndPorts": [{ "Host": "localhost", "Port": 5121 }],
      "AuthenticationOptions": {
        "AuthenticationProviderKey": "Bearer"
      }
    },
    {
      "UpstreamPathTemplate": "/api/customers/{everything}",
      "UpstreamHttpMethod": ["GET", "POST", "PUT", "DELETE", "PATCH"],
      "DownstreamPathTemplate": "/api/customers/{everything}",
      "DownstreamScheme": "http",
      "DownstreamHostAndPorts": [{ "Host": "localhost", "Port": 5122 }],
      "AuthenticationOptions": {
        "AuthenticationProviderKey": "Bearer"
      }
    },
    {
      "UpstreamPathTemplate": "/api/products/{everything}",
      "UpstreamHttpMethod": ["GET", "POST", "PUT", "DELETE", "PATCH"],
      "DownstreamPathTemplate": "/api/products/{everything}",
      "DownstreamScheme": "http",
      "DownstreamHostAndPorts": [{ "Host": "localhost", "Port": 5123 }],
      "AuthenticationOptions": {
        "AuthenticationProviderKey": "Bearer"
      }
    }
  ],
  "GlobalConfiguration": {
    "BaseUrl": "http://localhost:5000"
  }
}
```

**Explanation of the Important Keys:**

| Key                                   | Meaning                                                                               |
| ------------------------------------- | ------------------------------------------------------------------------------------- |
| `UpstreamPathTemplate`                | The URL called by the Frontend to reach the Gateway                                   |
| `DownstreamPathTemplate`              | The URL the Gateway forwards to the Service                                           |
| `DownstreamHostAndPorts`              | The actual address of the Service                                                     |
| `{everything}`                        | Preserves the rest of the URL (for example, `/api/orders/123` → forwards `/api/orders/123`) |
| `AuthenticationProviderKey: "Bearer"` | This route **requires a valid JWT Token**                                             |
| `AuthenticationProviderKey: ""`       | This route is **public** (for example, login or registration — no token required)     |

### Step 3: ApiGateway `Program.cs`

```csharp
using System.Text;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.IdentityModel.Tokens;
using Ocelot.DependencyInjection;
using Ocelot.Middleware;

var builder = WebApplication.CreateBuilder(args);

// 1. Load ocelot.json (separate; do not combine it into appsettings.json)
builder.Configuration
    .AddJsonFile("ocelot.json", optional: false, reloadOnChange: true);

// 2. Configure JWT validation at the Gateway
//    Ocelot uses this "Bearer" key to authenticate routes whose AuthenticationProviderKey = "Bearer"
builder.Services
    .AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer("Bearer", options =>
    {
        options.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuer = true,
            ValidateAudience = true,
            ValidateLifetime = true,
            ValidateIssuerSigningKey = true,
            ValidIssuer = builder.Configuration["Jwt:Issuer"],
            ValidAudience = builder.Configuration["Jwt:Audience"],
            IssuerSigningKey = new SymmetricSecurityKey(
                Encoding.UTF8.GetBytes(builder.Configuration["Jwt:SecretKey"]!))
        };
    });

// 3. CORS — configure it once at the Gateway; the services do not need it
builder.Services.AddCors(options =>
{
    options.AddPolicy("AllowAngular", policy =>
    {
        policy.WithOrigins("http://localhost:4200")
              .AllowAnyHeader()
              .AllowAnyMethod();
    });
});

// 4. Register Ocelot
builder.Services.AddOcelot();

var app = builder.Build();

app.UseCors("AllowAngular");
app.UseAuthentication();
app.UseAuthorization();

// Ocelot middleware — MUST be placed last, after UseAuth*
await app.UseOcelot();

app.Run();
```

### Step 4: Add the `Jwt` Configuration to `appsettings.json`

```json
{
  "Logging": {
    "LogLevel": {
      "Default": "Information",
      "Microsoft.AspNetCore": "Warning"
    }
  },
  "AllowedHosts": "*",
  "Jwt": {
    "SecretKey": "SuperSecretKeyMinimum32CharactersLong!",
    "Issuer": "MicroserviceShop",
    "Audience": "MicroserviceShopClient"
  }
}
```

> **Note:** This `SecretKey` MUST be **exactly the same** as the SecretKey in `AuthService/appsettings.json`. This shared "secret key" allows the Gateway to verify tokens generated by AuthService.

---

## 3. Building AuthService

### What does AuthService do?

1. **Registration** (`POST /api/auth/register`): Create an account, hash the password, and save it to the database
2. **Login** (`POST /api/auth/login`): Verify the password and issue a JWT Token
3. **Refresh the token** (`POST /api/auth/refresh`): Issue a new token when the old token expires

### Install the Required Packages

```bash
dotnet add package Microsoft.AspNetCore.Authentication.JwtBearer
dotnet add package BCrypt.Net-Next
```

### Model: `AppUser.cs`

```csharp
namespace AuthService.Models;

public class AppUser
{
    public Guid Id { get; set; }
    public string Username { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;

    // ⚠️ NEVER store passwords in plaintext!
    // Always store it in BCrypt-hashed format
    public string PasswordHash { get; set; } = string.Empty;

    public string Role { get; set; } = "Customer"; // "Customer" | "Admin" | "Staff"
    public bool IsActive { get; set; } = true;
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    // Refresh Token used to issue a new Access Token after expiration
    public string? RefreshToken { get; set; }
    public DateTime? RefreshTokenExpiry { get; set; }
}
```

### DTOs

```csharp
// Request DTOs
public class RegisterRequest
{
    public string Username { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
    public string Password { get; set; } = string.Empty;
}

public class LoginRequest
{
    public string Email { get; set; } = string.Empty;
    public string Password { get; set; } = string.Empty;
}

// Response DTO
public class AuthResponse
{
    public string AccessToken { get; set; } = string.Empty;
    public string RefreshToken { get; set; } = string.Empty;
    public DateTime ExpiresAt { get; set; }
    public string Role { get; set; } = string.Empty;
}
```

### Service: `TokenService.cs`

```csharp
using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using Microsoft.IdentityModel.Tokens;

namespace AuthService.Services;

public class TokenService
{
    private readonly IConfiguration _config;

    public TokenService(IConfiguration config)
    {
        _config = config;
    }

    /// <summary>
    /// Creates a JWT Access Token (short-lived — usually 15 minutes to 1 hour)
    /// </summary>
    public string GenerateAccessToken(AppUser user)
    {
        // Claims: information "embedded" in the token
        // Any service that reads the token can access this information
        var claims = new[]
        {
            new Claim(JwtRegisteredClaimNames.Sub, user.Id.ToString()),     // User ID
            new Claim(JwtRegisteredClaimNames.Email, user.Email),           // Email
            new Claim(ClaimTypes.Role, user.Role),                          // Role (Admin/Customer)
            new Claim(JwtRegisteredClaimNames.Jti, Guid.NewGuid().ToString()) // JWT unique ID
        };

        var key = new SymmetricSecurityKey(
            Encoding.UTF8.GetBytes(_config["Jwt:SecretKey"]!));

        var creds = new SigningCredentials(key, SecurityAlgorithms.HmacSha256);

        var token = new JwtSecurityToken(
            issuer: _config["Jwt:Issuer"],
            audience: _config["Jwt:Audience"],
            claims: claims,
            expires: DateTime.UtcNow.AddHours(1),  // Token expires after 1 hour
            signingCredentials: creds);

        return new JwtSecurityTokenHandler().WriteToken(token);
    }

    /// <summary>
    /// Creates a Refresh Token (long-lived — usually 7–30 days)
    /// Used to request a new Access Token after expiration
    /// </summary>
    public string GenerateRefreshToken()
    {
        // Random bytes → Base64 string (secure and unguessable)
        var randomBytes = new byte[64];
        using var rng = System.Security.Cryptography.RandomNumberGenerator.Create();
        rng.GetBytes(randomBytes);
        return Convert.ToBase64String(randomBytes);
    }
}
```

### Service: `AuthServiceImpl.cs`

```csharp
namespace AuthService.Services;

public class AuthServiceImpl : IAuthService
{
    private readonly IUserRepository _userRepo;
    private readonly TokenService _tokenService;

    public AuthServiceImpl(IUserRepository userRepo, TokenService tokenService)
    {
        _userRepo = userRepo;
        _tokenService = tokenService;
    }

    public async Task<AuthResponse> RegisterAsync(RegisterRequest request)
    {
        // 1. Check whether the email already exists
        if (await _userRepo.EmailExistsAsync(request.Email))
            throw new BadRequestException("Email has already been used.");

        // 2. Hash the password with BCrypt (NEVER store plaintext!)
        var passwordHash = BCrypt.Net.BCrypt.HashPassword(request.Password);

        // 3. Create the new user
        var user = new AppUser
        {
            Id = Guid.NewGuid(),
            Username = request.Username,
            Email = request.Email,
            PasswordHash = passwordHash,
            Role = "Customer" // Defaults to Customer
        };

        // 4. Create a Refresh Token and save it to the database
        user.RefreshToken = _tokenService.GenerateRefreshToken();
        user.RefreshTokenExpiry = DateTime.UtcNow.AddDays(30);

        await _userRepo.AddAsync(user);
        await _userRepo.SaveChangesAsync();

        // 5. Return the Access Token and Refresh Token
        return new AuthResponse
        {
            AccessToken = _tokenService.GenerateAccessToken(user),
            RefreshToken = user.RefreshToken,
            ExpiresAt = DateTime.UtcNow.AddHours(1),
            Role = user.Role
        };
    }

    public async Task<AuthResponse> LoginAsync(LoginRequest request)
    {
        // 1. Find the user by email
        var user = await _userRepo.GetByEmailAsync(request.Email)
            ?? throw new NotFoundException("Email or password is incorrect.");

        if (!user.IsActive)
            throw new PermissionException("The account has been locked.");

        // 2. Verify the password with BCrypt
        //    BCrypt.Verify() automatically compares the plaintext with the stored hash
        if (!BCrypt.Net.BCrypt.Verify(request.Password, user.PasswordHash))
            throw new NotFoundException("Email or password is incorrect.");

        // 3. Update with a new Refresh Token
        user.RefreshToken = _tokenService.GenerateRefreshToken();
        user.RefreshTokenExpiry = DateTime.UtcNow.AddDays(30);
        _userRepo.Update(user);
        await _userRepo.SaveChangesAsync();

        return new AuthResponse
        {
            AccessToken = _tokenService.GenerateAccessToken(user),
            RefreshToken = user.RefreshToken,
            ExpiresAt = DateTime.UtcNow.AddHours(1),
            Role = user.Role
        };
    }
}
```

### Controller: `AuthController.cs`

```csharp
[ApiController]
[Route("api/auth")]
public class AuthController : ControllerBase
{
    private readonly IAuthService _authService;

    [HttpPost("register")]
    public async Task<IActionResult> Register([FromBody] RegisterRequest request)
    {
        var result = await _authService.RegisterAsync(request);
        return StatusCode(201, result);
    }

    [HttpPost("login")]
    public async Task<IActionResult> Login([FromBody] LoginRequest request)
    {
        var result = await _authService.LoginAsync(request);
        return Ok(result);
    }
}
```

---

## 4. Complete Workflow

```
1. The USER logs in
   Angular ──POST /api/auth/login──→ Gateway ──→ AuthService
                                                      │
                               ←── { accessToken, refreshToken } ──┘
   Angular saves the token in localStorage

2. The USER calls an API that requires authentication
   Angular ──GET /api/orders──→ Gateway
      Header: Authorization: Bearer <accessToken>
                                │
              The Gateway validates the JWT (without calling AuthService!)
                                │
              If valid → forward to OrderService
              If invalid or expired → return 401 Unauthorized

3. The token expires (after 1 hour)
   Angular ──POST /api/auth/refresh──→ AuthService (send refreshToken)
   AuthService checks the refreshToken in the database
   If valid → issue a NEW accessToken
   If invalid → return 401 → Angular redirects to the Login page
```

**Why can the Gateway validate the token without calling AuthService?**

The JWT Token is **signed** with a secret `SecretKey`. Anyone who has that `SecretKey` can **verify** the token without contacting AuthService. The Gateway and AuthService **share the same `SecretKey`** — and that is the mechanism.

---

## 5. Protecting Endpoints in Each Service (Getting User Information from the Token)

After the Gateway validates the token and forwards the request to OrderService, OrderService can read user information from the token without querying the database:

```csharp
// In OrdersController.cs
[HttpPost]
[Authorize] // Requires a valid token
public async Task<IActionResult> CreateOrder([FromBody] CreateOrderRequest request)
{
    // Get the UserId from the Claims in the token
    var userId = User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value;
    var userRole = User.FindFirst(System.Security.Claims.ClaimTypes.Role)?.Value;

    // Only Admin users can create orders for someone else
    if (userRole != "Admin" && request.CustomerId.ToString() != userId)
        throw new PermissionException("You can only create orders for yourself.");

    var order = await _orderService.CreateOrderAsync(request);
    return StatusCode(201, order);
}

// Only Admin users can access this
[HttpDelete("{id}")]
[Authorize(Roles = "Admin")]
public async Task<IActionResult> DeleteOrder(Guid id)
{
    await _orderService.DeleteOrderAsync(id);
    return Ok();
}
```

To let OrderService read Claims from the token, add JWT configuration to `Program.cs` in **each service** (validation is sufficient; issuer SignIn is not required):

```csharp
// OrderService/Program.cs — add JWT validation
builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(options =>
    {
        options.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuerSigningKey = true,
            IssuerSigningKey = new SymmetricSecurityKey(
                Encoding.UTF8.GetBytes(builder.Configuration["Jwt:SecretKey"]!)),
            ValidateIssuer = false, // Gateway has already validated it; the service only needs to read Claims
            ValidateAudience = false
        };
    });
```

---

## 6. Recommended Folder Structure

```
MicroserviceShop/
│
├── ApiGateway/            ← Single entry point (port 5000)
│   ├── Program.cs         ← Ocelot config + JWT validation + CORS
│   ├── ocelot.json        ← Route rules and downstream addresses
│   └── appsettings.json   ← Jwt SecretKey, Issuer, Audience
│
├── AuthService/           ← Authentication management (port 5124)
│   ├── Models/
│   │   └── AppUser.cs
│   ├── Models/Request/
│   │   ├── RegisterRequest.cs
│   │   └── LoginRequest.cs
│   ├── Models/Response/
│   │   └── AuthResponse.cs
│   ├── Services/
│   │   ├── TokenService.cs       ← Creates JWT & Refresh Token
│   │   └── AuthServiceImpl.cs    ← Business logic for registration/login
│   ├── Controllers/
│   │   └── AuthController.cs
│   └── Program.cs
│
├── OrderService/   (port 5121) ← already exists
├── CustomerService/ (port 5122) ← already exists
└── CommonService/ ← Shared: ApiResponse, Exceptions, Specifications...
```

---

## 7. Reimplementation Checklist

### Step 1: ApiGateway

- [ ] Create the project with `dotnet new web -n ApiGateway`
- [ ] Add the `Ocelot` package
- [ ] Create `ocelot.json` with Routes and DownstreamHostAndPorts
- [ ] Configure CORS and JWT validation in `Program.cs`
- [ ] Load `ocelot.json` in `builder.Configuration`
- [ ] Add `AddOcelot()` and `await app.UseOcelot()`
- [ ] Test: call `GET localhost:5000/api/orders` and verify that it forwards successfully

### Step 2: AuthService

- [ ] Create the project with `dotnet new webapi -n AuthService`
- [ ] Add the packages: `JwtBearer`, `BCrypt.Net-Next`
- [ ] Create the `AppUser` model
- [ ] Create `AuthDbContext` and a migration
- [ ] Implement `TokenService` (GenerateAccessToken + GenerateRefreshToken)
- [ ] Implement `AuthServiceImpl` (Register + Login)
- [ ] Implement `AuthController`
- [ ] Configure the SecretKey in `appsettings.json`
- [ ] Test: call `POST /api/auth/login` and verify that it returns a token

### Step 3: Protect the Endpoints

- [ ] Add JWT validation to `OrderService/Program.cs`
- [ ] Add `[Authorize]` to endpoints that require protection
- [ ] Test through the Gateway: call without a token → 401, with a token → 200

> **Important Security Notes:**
>
> - `Jwt:SecretKey` must be sufficiently long (at least 32 characters), random, and **must not be committed to Git**
> - Use `dotnet user-secrets` or environment variables (in production)
> - Access Tokens should be short-lived (15–60 minutes); Refresh Tokens should be longer-lived (7–30 days)
> - Refresh Tokens must be stored in the database and deleted when the user logs out
