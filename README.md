# Enterprise CRUD API — .NET 8, ASP.NET Core, N-Tier Architecture

A production-grade ASP.NET Core 8 REST API demonstrating enterprise patterns:
**SOLID, N-Tier, Repository + Unit of Work, JWT with Refresh Token Rotation, RBAC, Audit Logging, Rate Limiting, and SQL Server Stored Procedures.**

---

## Architecture Overview

```
┌─────────────────────────────────────────────────────────┐
│                   EnterpriseApp.API                     │
│  Controllers · Middleware · Extensions · Program.cs     │
├─────────────────────────────────────────────────────────┤
│                EnterpriseApp.Application                │
│  Services · DTOs · Validators · AutoMapper Profiles     │
├─────────────────────────────────────────────────────────┤
│                  EnterpriseApp.Core                     │
│  Entities · Interfaces · Enums · BaseEntity             │
├─────────────────────────────────────────────────────────┤
│               EnterpriseApp.Infrastructure              │
│  DbContext · Repositories · UnitOfWork · TokenService   │
│  EF Configurations · Seeder · Stored Procedures         │
└─────────────────────────────────────────────────────────┘
```

---

## Quick Start (Visual Studio)

### Prerequisites
- Visual Studio 2022 (v17.8+)
- .NET 8 SDK
- SQL Server LocalDB (ships with VS) or SQL Server 2019+

### Steps

1. **Open solution**
   ```
   File → Open → Solution → EnterpriseApp.sln
   ```

2. **Update connection string** in `EnterpriseApp.API/appsettings.Development.json`:
   ```json
   "DefaultConnection": "Server=(localdb)\\mssqllocaldb;Database=EnterpriseAppDb;..."
   ```

3. **Generate EF Core migration** (Package Manager Console, set Infrastructure as default project):
   ```powershell
   Add-Migration InitialCreate -Project EnterpriseApp.Infrastructure -StartupProject EnterpriseApp.API
   Update-Database -Project EnterpriseApp.Infrastructure -StartupProject EnterpriseApp.API
   ```
   OR via CLI:
   ```bash
   dotnet ef migrations add InitialCreate --project EnterpriseApp.Infrastructure --startup-project EnterpriseApp.API
   dotnet ef database update --project EnterpriseApp.Infrastructure --startup-project EnterpriseApp.API
   ```

4. **Run stored procedures** against your DB:
   ```
   EnterpriseApp.Infrastructure/Data/StoredProcedures/StoredProcedures.sql
   ```

5. **Press F5** — the app auto-seeds roles and an admin user, then opens Swagger at:
   ```
   https://localhost:7001/swagger
   ```

---

## Default Seed Credentials

| Role  | Email                  | Password       |
|-------|------------------------|----------------|
| Admin | admin@enterprise.com   | Admin@123456!  |

---

## API Endpoints

### Auth (`/api/v1/auth`)
| Method | Endpoint              | Auth    | Description                          |
|--------|-----------------------|---------|--------------------------------------|
| POST   | `/register`           | None    | Register new user                    |
| POST   | `/login`              | None    | Login → access + refresh tokens      |
| POST   | `/refresh`            | None    | Rotate refresh token                 |
| POST   | `/revoke`             | JWT     | Logout / revoke refresh token        |
| POST   | `/change-password`    | JWT     | Change password, revokes all tokens  |
| GET    | `/me`                 | JWT     | Current user identity                |

### Products (`/api/v1/products`)
| Method | Endpoint              | Role             | Description               |
|--------|-----------------------|------------------|---------------------------|
| GET    | `/`                   | Any Auth         | Paginated + filtered list |
| GET    | `/{id}`               | Any Auth         | Single product            |
| POST   | `/`                   | Admin, Manager   | Create product            |
| PUT    | `/{id}`               | Admin, Manager   | Update product            |
| DELETE | `/{id}`               | Admin            | Soft-delete product       |
| GET    | `/low-stock?threshold=10` | Admin, Manager | SP-powered report     |

### Categories (`/api/v1/categories`)
| Method | Endpoint    | Role           | Description           |
|--------|-------------|----------------|-----------------------|
| GET    | `/`         | Any Auth       | All categories        |
| GET    | `/{id}`     | Any Auth       | Single category       |
| POST   | `/`         | Admin, Manager | Create category       |
| PUT    | `/{id}`     | Admin, Manager | Update category       |
| DELETE | `/{id}`     | Admin          | Soft-delete category  |

---

## Security Features

### JWT Access Token
- `HS256` signed, 15-minute expiry (configurable)
- Claims: `sub`, `email`, `jti`, `iat`, role claims
- Zero clock-skew tolerance

### Refresh Token Rotation
- Cryptographically random 64-byte tokens
- Stored hashed in DB with IP tracking
- **Reuse detection**: presenting a revoked token invalidates the entire token family
- Auto-cleanup of tokens older than 2× retention window
- All tokens revoked on password change

### Other Security
- ASP.NET Identity password hashing (PBKDF2)
- Account lockout after 5 failed attempts (15 min)
- Role-Based Authorization (`Admin`, `Manager`, `User`)
- Optimistic concurrency (RowVersion) on all entities
- SQL injection prevention via EF Core parameterized queries
- Rate limiting: 5 req/min on auth, 60 req/min on API
- Global exception handler (no stack trace leakage in prod)

---

## Key Design Patterns

| Pattern              | Implementation                              |
|----------------------|---------------------------------------------|
| Repository           | `IRepository<T>` → `BaseRepository<T>`     |
| Unit of Work         | `IUnitOfWork` → `UnitOfWork`               |
| Service Layer        | `IProductService`, `IAuthService`, etc.    |
| Dependency Injection | All interfaces registered in DI container  |
| Abstract Base Class  | `BaseEntity`, `BaseApiController`          |
| Options Pattern      | JWT, CORS config via `IConfiguration`      |
| Soft Delete          | `IsDeleted` flag + EF global query filters |
| Audit Trail          | `AuditLog` auto-written via `SaveChanges`  |
| Pagination           | `PagedResponse<T>` with metadata           |

---

## Database

- **ORM**: EF Core 8 with SQL Server
- **Optimistic Concurrency**: `RowVersion` on all entities
- **Soft Deletes**: Global EF query filters (transparent)
- **Stored Procedures**: `usp_GetLowStockProducts`, `usp_GetProductsReport`, etc.
- **Triggers**: Zero-price guard, auto OutOfStock on zero stock
- **Indexes**: Covering, filtered, and composite indexes

---

## Configuration (appsettings.json)

```json
{
  "Jwt": {
    "SecretKey": "CHANGE_THIS_IN_PRODUCTION",
    "AccessTokenExpiryMinutes": "15",
    "RefreshTokenExpiryDays": "7"
  },
  "Cors": {
    "AllowedOrigins": ["http://localhost:3000"]
  }
}
```

> ⚠️ **Production**: Store `Jwt:SecretKey` in Azure Key Vault, AWS Secrets Manager, or environment variables — never in source control.

---

## CI/CD

GitHub Actions workflow at `.github/workflows/ci-cd.yml`:
- Restore → Build → Test → Security scan → Publish on `main`
