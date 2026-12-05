# Email OTP Verification (Flow B)

## Overview

The email OTP verification feature was added to `AuthService` according to **Flow B**:

- When registering: The user provides an email → The system creates an account with `IsEmailVerified = false` → Sends a 6-digit OTP → The user enters the OTP → The account is activated.
- When forgetting a password: The user enters an email → Receives an OTP → Enters the OTP and new password → Password changed successfully.
- The OTP is temporarily stored in **Redis with a 5-minute TTL**; no new database table is required.
- Emails are sent through **NotificationService** (a separate microservice) via **RabbitMQ**.

---

## Architecture

```
[Frontend]
    │
    ▼
[AuthService]
    ├── Generate a 6-digit OTP
    ├── Store in Redis: otp:register:{email} or otp:reset:{email}  (TTL 5 minutes)
    └── Publish OtpRequestedEvent → RabbitMQ
                                        │
                                        ▼
                               [NotificationService]  ← Consumer
                                        │
                                        └── Send Email (MailKit/SMTP)
```

---

## Changed Files

### CommonService

#### [NEW] `Events/OtpRequestedEvent.cs`
Event published from `AuthService` and consumed by `NotificationService`.

```csharp
public class OtpRequestedEvent
{
    public string Email   { get; set; }  // Recipient email
    public string OtpCode { get; set; }  // 6-digit OTP code
    public string OtpType { get; set; }  // "REGISTER" | "RESET_PASSWORD"
}
```

---

### AuthService

#### [MODIFY] `Models/AppUser.cs`
Adds a field that tracks the email verification status:
```csharp
public bool IsEmailVerified { get; set; } = false;
```

#### [NEW] `Models/Request/SendOtpRequest.cs`
Request body for the OTP sending API:
```csharp
public class SendOtpRequest { string Email; }
```

#### [NEW] `Models/Request/VerifyEmailRequest.cs`
Request body for the API that verifies the OTP during registration:
```csharp
public class VerifyEmailRequest { string Email; string OtpCode; }
```

#### [MODIFY] `Models/Request/ResetPasswordRequest.cs`
Request body for the password reset API:
```csharp
public class ResetPasswordRequest { string Email; string OtpCode; string NewPassword; }
```

#### [MODIFY] `Services/Interface/IAuthService.cs`
Adds 4 new method signatures:
```csharp
Task SendOtpRegisterAsync(SendOtpRequest request);
Task VerifyEmailAsync(VerifyEmailRequest request);
Task SendOtpResetPasswordAsync(SendOtpRequest request);
Task ResetPasswordAsync(ResetPasswordRequest request);
```

#### [MODIFY] `Services/AuthServiceImpl.cs`

**Change `LoginAsync`:** Block login if `IsEmailVerified = false`:
```csharp
if (!user.IsEmailVerified)
    throw new BadRequestException("The account has not been verified by email...");
```

**4 new OTP methods:**

| Method | Function |
|---|---|
| `SendOtpRegisterAsync` | Check that the email does not exist → generate OTP → save to Redis → publish event |
| `VerifyEmailAsync` | Retrieve the OTP from Redis → compare it → set `IsEmailVerified = true` → delete the OTP |
| `SendOtpResetPasswordAsync` | Find the user → generate OTP → save to Redis → publish event |
| `ResetPasswordAsync` | Retrieve the OTP from Redis → compare it → BCrypt hash the new password → delete the OTP |

**Private helper:**
```csharp
private static string GenerateOtp()
    => Random.Shared.Next(100000, 999999).ToString();
```

#### [MODIFY] `Controllers/AuthController.cs`
4 new endpoints (all `[AllowAnonymous]`):

| Method | Route | Function |
|---|---|---|
| `POST` | `/api/v1/auth/send-otp-register` | Send OTP to verify registration email |
| `POST` | `/api/v1/auth/verify-email` | Verify OTP → activate account |
| `POST` | `/api/v1/auth/send-otp-reset` | Send OTP to reset password |
| `POST` | `/api/v1/auth/reset-password` | Verify OTP → change to new password |

---

## Database Migration

Because `IsEmailVerified` was added to `AppUser`, run the migration:

```bash
# Install dotnet-ef if it is not already available
dotnet tool install --global dotnet-ef --version 8.0.*

# Inside the AuthService directory
dotnet ef migrations add AddIsEmailVerified
dotnet ef database update
```

> ⚠️ Note: `dotnet ef database update` requires PostgreSQL to be running (`docker-compose up -d`)

---

## Redis Keys

| Key | TTL | Purpose |
|---|---|---|
| `otp:register:{email}` | 5 minutes | Account registration OTP |
| `otp:reset:{email}` | 5 minutes | Password reset OTP |

The OTP is deleted immediately after successful use (it can only be used once).

---

## Next Steps (TODO)

- [ ] Create a new `NotificationService` to consume `OtpRequestedEvent` and send real email through SMTP (MailKit).
- [ ] Update the Angular frontend: add the OTP flow to the Registration and Forgot Password pages.
- [ ] Consider adding a limit on the number of incorrect OTP entries (Rate Limiting) for security.
