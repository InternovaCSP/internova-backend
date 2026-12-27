<div align="center">

<h1>Internova Backend API</h1>

<p>
  <strong>ASP.NET Core Web API (.NET 10)</strong> for <strong>Internova — University Internship &amp; Industry Matching Portal</strong><br />
  Built with Clean Architecture inside a single modular API project, Dapper, SQL Server, Azure Blob Storage, and SignalR.
</p>

<p>
  <img src="https://img.shields.io/badge/.NET-10.0-512BD4?style=flat-square&logo=dotnet&logoColor=white" alt=".NET 10" />
  <img src="https://img.shields.io/badge/Dapper-2.1-0F766E?style=flat-square" alt="Dapper" />
  <img src="https://img.shields.io/badge/SQL%20Server-Azure%20SQL-CC2927?style=flat-square&logo=microsoftsqlserver&logoColor=white" alt="SQL Server" />
  <img src="https://img.shields.io/badge/Azure-Blob%20Storage-0078D4?style=flat-square&logo=microsoftazure&logoColor=white" alt="Azure Blob Storage" />
  <img src="https://img.shields.io/badge/SignalR-Realtime-2563EB?style=flat-square" alt="SignalR" />
  <img src="https://img.shields.io/badge/Tests-xUnit-16A34A?style=flat-square" alt="xUnit" />
  <img src="https://img.shields.io/badge/Deploy-Azure%20Web%20App-0078D4?style=flat-square&logo=microsoftazure&logoColor=white" alt="Azure Web App" />
</p>

<p>
  <a href="#architecture">Architecture</a> &nbsp;·&nbsp;
  <a href="#getting-started">Getting Started</a> &nbsp;·&nbsp;
  <a href="#configuration">Configuration</a> &nbsp;·&nbsp;
  <a href="#api-endpoints">API Endpoints</a> &nbsp;·&nbsp;
  <a href="#security">Security</a> &nbsp;·&nbsp;
  <a href="#cicd">CI/CD</a>
</p>

</div>

---

## Overview

This service powers the **Internova** Student, Company, and Admin portals:

- **Authentication & RBAC** — JWT authentication with PBKDF2 password hashing (`PasswordHasher<User>`), `Student` / `Company` / `Admin` roles, and company approval policy enforcement.
- **Core Matching Flows** — Internships, applications, pipeline/KPI analytics, interview scheduling, and student/company profiles.
- **Campus Collaboration** — University projects, competitions, peer-learning seminar voting, and Daily.co-backed breakout rooms.
- **Storage & Realtime** — Azure Blob Storage uploads (resume PDFs & profile avatars) and SignalR real-time notifications (`/hubs/notifications`).

---

## Architecture

Structured using **Clean Architecture inside a single `Internova.Api` project** with strict inward dependency direction.

```mermaid
flowchart LR
  P["Presentation<br/>(Controllers, SignalR Hub,<br/>Middleware, Auth Policies)"]
  A["Application<br/>(DTOs &amp; Interfaces)"]
  I["Infrastructure<br/>(Dapper Repositories,<br/>Blob, Auth, Email, Daily.co)"]
  D["Domain<br/>(Entities &amp; Enums)"]

  P --> A
  I --> A
  A --> D
  I --> D
```

<details>
<summary><strong>View Directory Structure</strong></summary>

```text
internova-backend/
├── .github/workflows/
│   ├── backend-deploy.yml                 # Azure Web App deploy (main → internovaServer)
│   └── dotnet-ci.yml                      # Restore, build & test CI (develop, main)
├── Internova.slnx                         # Internova.Api + tests/Internova.Tests
├── scripts/
│   ├── schema.sql                         # Canonical SQL Server schema (embedded in API)
│   └── seed_data.sql                      # Local dev seed data (never run in production)
├── docs/
│   ├── Guides/                            # Operations documentation
│   └── architecture/                      # System, deployment & authentication architecture
├── Internova.Api/
│   ├── Domain/                            # Entities & enums (zero framework/DB dependencies)
│   ├── Application/                       # DTOs & service/repository interfaces
│   ├── Infrastructure/
│   │   ├── Data/                          # DbConnectionFactory, DatabaseInitializer
│   │   ├── Repositories/                  # 12 parameterized Dapper repositories
│   │   ├── Services/                      # AuthService, BlobStorageService, EmailService, MeetingService
│   │   └── DependencyInjection.cs         # AddInfrastructure()
│   ├── Presentation/
│   │   ├── Authorization/                 # CompanyApprovalRequirement
│   │   ├── Controllers/                   # 15 thin REST controllers
│   │   ├── Extensions/                    # ClaimsPrincipalExtensions, ServiceCollectionExtensions
│   │   ├── Hubs/                          # NotificationHub
│   │   ├── Middleware/                    # GlobalExceptionHandler
│   │   └── Requests/                      # Multipart form payload models
│   ├── appsettings.json                   # Base config (no secrets)
│   ├── appsettings.Development.example.json
│   └── Program.cs                         # Minimal composition root
└── tests/
    └── Internova.Tests/                   # xUnit unit & integration tests
```

</details>

---

## Getting Started

### Prerequisites

- [.NET 10 SDK](https://dotnet.microsoft.com/download)
- SQL Server / SQLEXPRESS / LocalDB (or Azure SQL Database)

### 1. Configure Local Secrets

Never store real secrets in tracked files. `Internova.Api/appsettings.Development.json` is git-ignored — copy from the example and configure secrets with `dotnet user-secrets`:

```powershell
# Create local dev settings (git-ignored)
Copy-Item Internova.Api/appsettings.Development.example.json Internova.Api/appsettings.Development.json

# Store sensitive values in User Secrets
cd Internova.Api
dotnet user-secrets init
dotnet user-secrets set "Jwt:Key" "<32+-character-random-secret>"
dotnet user-secrets set "Jwt:Issuer" "Internova"
dotnet user-secrets set "Jwt:Audience" "InternovaUsers"

# Optional integrations
dotnet user-secrets set "AzureBlob:ConnectionString" "<azure-blob-connection-string>"
dotnet user-secrets set "DailyCo:ApiKey" "<daily-co-api-key>"

# Optional: bootstrap an Admin account in Development (min 12-char password)
dotnet user-secrets set "SeedAdmin:Email" "admin@internova.com"
dotnet user-secrets set "SeedAdmin:Password" "<strong-12+-char-password>"
```

### 2. Restore, Build & Test

```powershell
dotnet restore
dotnet build --configuration Release
dotnet test --configuration Release --filter "Category!=LocalDb"
```

### 3. Run the API

```powershell
dotnet run --project Internova.Api
```

| Resource | Local URL |
| :--- | :--- |
| **API Base (HTTP)** | `http://localhost:5128` |
| **API Base (HTTPS)** | `https://localhost:7044` |
| **Swagger UI** | `http://localhost:5128/swagger` |
| **Health Check** | `GET http://localhost:5128/api/health/ping` |
| **SignalR Hub** | `http://localhost:5128/hubs/notifications` |

> In `Development`, `DatabaseInitializer` automatically verifies the database and applies the embedded `scripts/schema.sql`. It does **not** run in non-Development environments.

---

## Configuration

| Key | Required | Description |
| :--- | :---: | :--- |
| `ConnectionStrings:DefaultConnection` | Yes | SQL Server / Azure SQL connection string |
| `Jwt:Key` | Yes | HMAC-SHA256 signing key (32+ random characters); API exits at startup if missing |
| `Jwt:Issuer` | Yes | Token issuer (`Internova`) |
| `Jwt:Audience` | Yes | Token audience (`InternovaUsers`) |
| `AllowedOrigins` | Prod | Array of allowed CORS origins for `DeployedCorsPolicy` |
| `AzureBlob:ConnectionString` | Uploads | Azure Storage connection string for resumes & avatars |
| `AzureBlob:ContainerName` | No | Resume blob container name (default: `resumes`) |
| `DailyCo:ApiKey` | Meetings | Daily.co API key for breakout room video links |
| `SeedAdmin:Email` / `SeedAdmin:Password` | No | Optional Development bootstrap Admin (skipped unless both set; password must be **12+ chars**) |
| `SeedAdmin:FullName` | No | Optional display name for the bootstrap Admin |

---

## API Endpoints

| Area | Base Route | Key Endpoints &amp; Access |
| :--- | :--- | :--- |
| **Auth** | `/api/auth` | `POST /register`, `POST /login` (public) · `GET /me`, `POST /change-password`, `DELETE /account` (auth) |
| **Profile &amp; Settings** | `/api/profile`, `/api/settings` | `GET / PUT` profile (multipart avatar) &amp; notification/theme preferences (auth) |
| **Student** | `/api/student` | `PUT /profile` academic profile &amp; resume PDF upload (`Student`) |
| **Internships** | `/api/internships` | `GET` public listings · `GET /my/postings`, `POST` (approved `Company`), `PUT`/`DELETE /{id}` (`Company`) |
| **Applications** | `/api/applications` | `POST /apply`, `GET /student`, `/pipeline-stats`, `/kpi-stats` (`Student`) · `GET /company`, `PATCH /{id}/status` (`Company`) · `GET /student/{id}/profile` (`Company`, `Admin`) |
| **Interviews** | `/api/interviews` | `POST /schedule`, `GET /company` (`Company`) · `GET /student` (`Student`) |
| **Admin** | `/api/admin` | `GET /stats`, `/companies`, `/companies/pending`, `/internships/pending` · `PATCH /companies/{id}/status`, `/internships/{id}/status` (`Admin`) |
| **Projects** | `/api/projects` | `GET` (public) · `POST` (auth) · `POST /{id}/join`, `GET /my-requests` (`Student`) · `DELETE /{id}` (`Admin`) |
| **Competitions** | `/api/competitions` | `GET` (public) · `POST`, `PUT /{id}`, `DELETE /{id}` (`Admin`) |
| **Seminars** | `/api/seminars` | `GET`, `GET /{id}` (public) · `POST`, `POST /{id}/vote` (`Student`) |
| **Breakout Rooms** | `/api/breakout-rooms` | `GET /active` (auth) · `POST`, `POST /{id}/complete` (`Student`) |
| **Notifications** | `/api/notifications` | `GET`, `PUT /{id}/read`, `PUT /read-all` (auth) · SignalR: `/hubs/notifications` |
| **Health** | `/api/health` | `GET /ping`, `GET /db` |

Sample HTTP requests are available in [`Internova.Api/Internova.Api.http`](Internova.Api/Internova.Api.http).

---

## Security

- **Secrets hygiene**: `appsettings.Development.json` is git-ignored; configure secrets via `dotnet user-secrets` locally and Azure App Settings / Key Vault in production.
- **Startup guard**: API refuses to start if `Jwt:Key` is missing or left as a placeholder.
- **Safe Admin seeding**: No default Admin password is hardcoded; `DatabaseInitializer` runs only in `Development` and requires an explicit 12+ character `SeedAdmin:Password`.
- **Parameterized SQL**: All Dapper and `SqlCommand` queries use bound parameters.
- **Password hashing & RBAC**: Uses ASP.NET Core Identity `PasswordHasher<User>` and strictly rejects self-registration of `Admin` accounts.

> **Important:** `scripts/seed_data.sql` is strictly for local development and testing — do **not** run it against production databases.

---

## CI/CD

| Workflow | Trigger | Actions |
| :--- | :--- | :--- |
| [.NET CI](.github/workflows/dotnet-ci.yml) | Push & PR to `develop`, `main` | Restore → Release build → `dotnet test --filter "Category!=LocalDb"` |
| [Deploy .NET 10 Backend](.github/workflows/backend-deploy.yml) | Push to `main` | Publishes `Internova.Api` (.NET 10) and deploys to Azure Web App `internovaServer` |

---

## Documentation

- [`docs/architecture/`](docs/architecture/) — System, deployment, and authentication architecture docs
- [`docs/Guides/`](docs/Guides/) — Operations guides

---

<div align="center">
  <sub>Part of the <strong>Internova</strong> platform · Frontend: <a href="../internova-frontend">internova-frontend</a> · Licensed under MIT</sub>
</div>
