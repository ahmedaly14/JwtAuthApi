# JWT Auth API — ASP.NET Core 8

A production-ready Web API template featuring **JWT Authentication**, **Refresh Tokens**, **Role-Based Authorization**, **Email Confirmation**, **Google OAuth**, **Rate Limiting**, and **Serilog Logging**.

---

## 🚀 Quick Start

### 1. Prerequisites
- [.NET 8 SDK](https://dotnet.microsoft.com/download/dotnet/8)
- SQL Server (LocalDB works for development)
- A Gmail account (or other SMTP provider) for email

### 2. Clone & Configure

```bash
git clone <your-repo-url>
cd JwtAuthApi
```

Update `appsettings.json` with your values:

| Key | Description |
|-----|-------------|
| `ConnectionStrings:DefaultConnection` | SQL Server connection string |
| `JwtSettings:Key` | ≥ 32-character secret key (keep secret!) |
| `EmailSettings:SenderEmail` | Your SMTP sender address |
| `EmailSettings:SenderPassword` | Your Gmail App Password |
| `GoogleAuthSettings:ClientId` | Google OAuth 2.0 Client ID |
| `AppBaseUrl` | Your app's public base URL |

### 3. Database Migration

```bash
# Package Manager Console
Add-Migration InitialCreate -OutputDir Data/Migrations
Update-Database

# OR .NET CLI
dotnet ef migrations add InitialCreate --output-dir Data/Migrations
dotnet ef database update
```

### 4. Run

```bash
dotnet run
```

Swagger UI is available at **`https://localhost:5001`** (or the root URL in development).

---

## 📦 NuGet Packages

| Package | Purpose |
|---------|---------|
| `Microsoft.AspNetCore.Authentication.JwtBearer` | JWT Bearer authentication |
| `Microsoft.AspNetCore.Identity.EntityFrameworkCore` | ASP.NET Core Identity + EF |
| `Microsoft.EntityFrameworkCore.SqlServer` | SQL Server EF provider |
| `Serilog.AspNetCore` | Structured logging |
| `Serilog.Sinks.Console` | Log to console |
| `Serilog.Sinks.File` | Log to rolling file |
| `AspNetCoreRateLimit` | IP-based rate limiting |
| `Google.Apis.Auth` | Google ID token verification |
| `MailKit` | SMTP email sending |
| `Swashbuckle.AspNetCore` | Swagger / OpenAPI |

```bash
dotnet add package Microsoft.AspNetCore.Authentication.JwtBearer --version 8.0.0
dotnet add package Microsoft.AspNetCore.Identity.EntityFrameworkCore --version 8.0.0
dotnet add package Microsoft.EntityFrameworkCore.SqlServer --version 8.0.0
dotnet add package Microsoft.EntityFrameworkCore.Tools --version 8.0.0
dotnet add package Serilog.AspNetCore --version 8.0.0
dotnet add package Serilog.Sinks.Console --version 5.0.1
dotnet add package Serilog.Sinks.File --version 5.0.0
dotnet add package Serilog.Settings.Configuration --version 8.0.0
dotnet add package AspNetCoreRateLimit --version 4.0.2
dotnet add package Google.Apis.Auth --version 1.68.0
dotnet add package MailKit --version 4.3.0
dotnet add package Swashbuckle.AspNetCore --version 6.5.0
```

---

## 📁 Folder Structure

```
JwtAuthApi/
├── Controllers/
│   ├── AuthController.cs       # All auth endpoints
│   └── TestController.cs       # Role-based test endpoints
├── Configurations/
│   ├── JwtSettings.cs
│   ├── EmailSettings.cs
│   └── GoogleAuthSettings.cs
├── Data/
│   ├── ApplicationDbContext.cs
│   └── RoleSeeder.cs
├── DTOs/
│   ├── RegisterDto.cs
│   ├── LoginDto.cs
│   ├── AuthResponseDto.cs
│   └── AdditionalDtos.cs       # All other DTOs
├── Middleware/
│   └── ExceptionHandlingMiddleware.cs
├── Models/
│   ├── ApplicationUser.cs
│   ├── RefreshToken.cs
│   └── ApiResponse.cs
├── Services/
│   ├── IJwtTokenService.cs / JwtTokenService.cs
│   ├── IEmailService.cs / EmailService.cs
│   └── IGoogleAuthService.cs / GoogleAuthService.cs
├── appsettings.json
├── appsettings.Development.json
└── Program.cs
```

---

## 🔗 API Endpoints

### Auth (`/api/auth`)

| Method | Endpoint | Auth | Description |
|--------|----------|------|-------------|
| `POST` | `/register` | ❌ | Register new user |
| `POST` | `/confirm-email` | ❌ | Confirm email via token |
| `POST` | `/resend-confirmation` | ❌ | Resend confirmation email |
| `POST` | `/login` | ❌ | Login → JWT + Refresh Token (rate-limited: 5/min) |
| `POST` | `/refresh-token` | ❌ | Rotate access + refresh tokens |
| `POST` | `/revoke-token` | ✅ | Logout / revoke refresh token |
| `POST` | `/forgot-password` | ❌ | Send password reset email |
| `POST` | `/reset-password` | ❌ | Reset password with token |
| `POST` | `/google-login` | ❌ | Login via Google ID token |
| `GET`  | `/me` | ✅ | Get current user info |

### Test (`/api/test`)

| Method | Endpoint | Required Role | Description |
|--------|----------|---------------|-------------|
| `GET` | `/public` | None | Public access |
| `GET` | `/user-only` | User or Admin | User area |
| `GET` | `/admin-only` | Admin | Admin area |

---

## 🔐 Authentication Flow

### Standard Login
```
Client → POST /api/auth/login
       ← { accessToken, refreshToken, expiration, email, roles }

Client → GET /api/auth/me (Authorization: Bearer <accessToken>)
       ← { id, email, fullName, roles, ... }
```

### Token Refresh
```
Client → POST /api/auth/refresh-token { accessToken, refreshToken }
       ← { new accessToken, new refreshToken, expiration }
```

### Google Login
```
Client → Google Sign-In → receives idToken
Client → POST /api/auth/google-login { idToken }
       ← { accessToken, refreshToken, expiration, email, roles }
```

---

## ⚙️ Configuration Reference

### JWT Settings
```json
"JwtSettings": {
  "Key": "YourSuperSecretKeyHere_MinLength32Chars!!",
  "Issuer": "JwtAuthApi",
  "Audience": "JwtAuthApiUsers",
  "ExpiresInMinutes": 60,
  "RefreshTokenExpiresInDays": 7
}
```

### Rate Limiting
```json
"IpRateLimiting": {
  "EnableEndpointRateLimiting": true,
  "GeneralRules": [
    { "Endpoint": "POST:/api/auth/login", "Period": "1m", "Limit": 5 }
  ]
}
```

---

## 🌱 Seed Data

On startup, the app seeds:
- Roles: **Admin**, **User**
- Admin account: `admin@jwtauthapi.com` / `Admin@123456!`

> ⚠️ **Change the admin credentials before deploying to production!**

---

## 🏗️ Architecture

- **Clean Architecture**: Controllers → Services → Data, with DTOs as boundaries
- **Options Pattern**: All settings injected via `IOptions<T>`
- **SOLID**: Interfaces for all services, single-responsibility controllers
- **ApiResponse\<T\>**: Unified response envelope `{ success, message, data }`
- **Global Exception Middleware**: Catches all unhandled exceptions, returns ProblemDetails JSON
- **Structured Logging**: Serilog with context enrichment, console + rolling file sinks

---

## 🔒 Security Notes

- Refresh tokens stored as plain strings in the DB — consider adding HMAC hashing for production
- Rate limiting configured via `AspNetCoreRateLimit` on login and forgot-password endpoints
- Password reset and registration emails return 200 regardless of account existence (prevents user enumeration)
- Email confirmation is enforced before login is allowed
- `ClockSkew = TimeSpan.Zero` removes the default 5-minute JWT tolerance
- Lockout enabled: 5 failed attempts → 5-minute lockout
