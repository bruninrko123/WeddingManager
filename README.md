# WedPilot (WeddingManager)

A multi-user wedding planning web application built with **ASP.NET Core (.NET 10)**, **Angular 21**, **PostgreSQL**, and **AWS S3** *(internal codebase/solution names remain `WeddingManager`)*.

WedPilot helps couples and wedding planners organize checklists, track vendor negotiations, store contracts and invoices privately, and collaborate across multiple weddings with fine-grained, per-wedding role permissions.

---

## 1. Project Overview & Problem Statement

Planning a wedding involves dozens of moving parts: recurring deadlines, vendor quotes and contracts, shared checklists, and multiple collaborators (partners, professional planners, family members, and bridal party helpers).

Using generic spreadsheets or chat threads quickly runs into two problems:
- **Scattered vendor context:** Quotes, negotiation notes, PDF contracts, and invoices get buried across emails and messaging apps.
- **All-or-nothing access:** Not every helper should be able to delete tasks, inspect confidential vendor contracts, view budgets, or alter wedding settings.

**WedPilot** (`WeddingManager`) solves this by providing dedicated, role-scoped workspaces for each wedding—combining task management, a vendor pipeline and document vault, email-locked collaborator invitations, and personal account management behind a layered REST API and a modern Angular interface.

---

## 2. Motivation

This is a **self-directed learning and portfolio project** created to deepen my practical knowledge of full-stack software engineering and backend architecture. Rather than building a minimal CRUD demo, I used this project to explore:
- **Clean / Layered Architecture** in .NET with explicit dependency inversion between domain rules, application use cases, and infrastructure adapters.
- **Stateful, per-resource authorization** using ASP.NET Core policy-based `AuthorizationHandler`s rather than coarse global roles.
- **Private cloud object storage** with AWS S3, compensating cleanup on persistence failures, and authenticated binary streaming to the browser.
- **Modern Angular 21 patterns** including standalone components, Signals, Reactive Forms, functional route guards/interceptors, and Vitest unit testing.

---

## 3. Technologies

| Layer | Technologies |
| --- | --- |
| **Backend** | C#, .NET 10 (`net10.0`), ASP.NET Core Web API, Entity Framework Core 10 (`Npgsql`), OpenAPI, HS256 JWT Bearer Auth, MailKit (SMTP) |
| **Frontend** | Angular 21 (Standalone Components, Signals, Reactive Forms), TypeScript 5.9, Vitest |
| **Database** | PostgreSQL (hosted locally in Docker during development) with EF Core Code-First Migrations |
| **Cloud Storage** | AWS S3 (`AWSSDK.S3`, `AWSSDK.Extensions.NETCore.Setup`) for private vendor documents, user avatars, and wedding images |

> **Note on Docker:** Full-stack containerization is available via `docker-compose.yml` (`db`, `api`, and `web` containers), while AWS S3 storage remains in AWS.

---

## 4. Architecture

The backend follows **Clean / Layered Architecture**, where inner layers define contracts and domain rules while outer layers handle HTTP transport, EF Core persistence, and AWS SDK integration:

```mermaid
flowchart LR
  SPA["Angular 21 SPA\n(core / shared / features)"] -->|HTTPS + JWT Bearer| API["WeddingManager.Api\nControllers & Policy Auth"]
  API --> APP["WeddingManager.Application\nServices, DTOs & Interfaces"]
  APP --> DOM["WeddingManager.Domain\nEntities, Enums & Role Matrix"]
  INFRA["WeddingManager.Infraestructure\nEF Core, S3 Storage, JWT & Hashing"] -->|implements interfaces| APP
  INFRA --> DOM
  INFRA --> PG[("PostgreSQL")]
  INFRA --> S3[("AWS S3 Bucket")]
```

### Backend Solution Structure (`backend/backend.slnx`)
- **`WeddingManager.Domain`**: Core entities (`User`, `Wedding`, `WeddingUser`, `WeddingTask`, `Supplier`, `SupplierDocument`, `WeddingImage`, `Expense`, `ExpenseInstallment`, `PasswordResetToken`, `WeddingInvitation`), domain enums (`WeddingRole`, `WeddingPermission`, `SupplierStatus`, `SupplierCategory`, `DocumentType`, `WeddingImageCategory`, `ExpenseStatus`, `ExpenseType`), and the centralized `WeddingRolePermissions` matrix. Zero external framework dependencies.
- **`WeddingManager.Application`**: Application services (`AuthService`, `AccountService`, `WeddingService`, `WeddingMemberService`, `WeddingInvitationService`, `WeddingTaskService`, `SupplierService`, `SupplierDocumentService`, `WeddingImageService`, `BudgetService`), DTOs (`DTOs/`), and repository/infrastructure abstractions (`IUserRepository`, `IPasswordResetTokenRepository`, `IWeddingInvitationRepository`, `IWeddingRepository`, `IWeddingUserRepository`, `IWeddingTaskRepository`, `ISupplierRepository`, `ISupplierDocumentRepository`, `IWeddingImageRepository`, `IExpenseRepository`, `IFileStorage`, `IEmailSender`, `ITokenService`, `IPasswordHasherService`).
- **`WeddingManager.Infraestructure`** *(preserved original project name)*: `AppDbContext` and EF Core migrations, repository implementations, `SmtpEmailSender` (MailKit) / `ConsoleEmailSender`, `JwtTokenService`, `PasswordHasherService` (`PasswordHasher<User>`), and `S3FileStorage`.
- **`WeddingManager.Api`**: REST controllers, `Program.cs` DI wiring, and dynamic policy-based authorization (`WeddingPolicies`, `WeddingPermissionRequirement`, `WeddingPermissionHandler`).

### Frontend Structure (`frontend/WeddingManager.Web/src/app`)
- **`core/`**: `AuthService`, `authInterceptor`, `authGuard` / `guestGuard` / `weddingPermissionGuard`, `WeddingPermissionService`, `AccountService`, `UserAvatarService` (authenticated Blob caching).
- **`shared/`**: Reusable UI components such as `UserAvatarComponent`.
- **`features/`**: Feature-scoped modules for `auth` (`LoginComponent`, `RegisterComponent`, `ForgotPasswordComponent`, `ResetPasswordComponent`, `InviteAcceptComponent`), `account` (`AccountComponent`), `wedding` (`WeddingHubComponent`, `WeddingShellComponent`, `WeddingOverviewComponent`, `WeddingPeopleComponent`, `WeddingGalleryComponent`, `WeddingBudgetComponent`, `WeddingSettingsComponent`), `wedding-tasks` (`WeddingTaskManager`), and `suppliers` (`SupplierManagerComponent`, `SupplierDetailComponent`, `SupplierFormComponent`, `DocumentPreviewModalComponent`).

---

## 5. Key Features

### JWT Authentication, Password Reset & Personal Account Management
- Account registration and login with salted password hashing (`Microsoft.AspNetCore.Identity.PasswordHasher<User>`) and 7-day signed **HS256 JWTs** carrying `NameIdentifier`, `Email`, and `Name` claims.
- **Forgot / Reset Password** (`/forgot-password`, `/reset-password`): single-use 30-minute reset tokens stored as SHA-256 hashes and delivered via `IEmailSender` (Gmail SMTP via MailKit or `ConsoleEmailSender` locally).
- Angular `authInterceptor` attaches Bearer tokens automatically and logs out cleanly on unexpected `401` responses.
- Dedicated **`/account`** page for updating display name, a 300-character collaborator bio, profile photo (stored privately in S3), password-confirmed email changes (issuing a refreshed JWT), and password updates.

### Email-Locked Wedding Invitations (`/invite?token=...`)
- Owners and Partners (`ManageMembers`) can invite collaborators by email whether they already have a WedPilot account or not.
- Invitations are **email-locked**, expire in 7 days, store only a SHA-256 token hash, and return a copyable invite URL alongside email delivery status (plus **Resend** token rotation and **Revoke**).

### Role-Based Authorization & Dynamic Per-Wedding Permissions
Users can belong to multiple weddings with a different role in each. Instead of embedding static permissions inside the JWT, `Program.cs` dynamically registers **one ASP.NET Core authorization policy per `WeddingPermission` enum value** (13 policies total). On each request, `WeddingPermissionHandler` resolves the wedding ID from route parameters (`weddingId` or `id`), loads the caller's `WeddingUser` membership, and evaluates `WeddingRolePermissions.HasPermission(membership.Role, requirement.Permission)`.

| Capability | Owner | Partner | Planner | Member |
| --- | :---: | :---: | :---: | :---: |
| View wedding, tasks & active/archived suppliers | Yes | Yes | Yes | Yes |
| Create & update checklist tasks | Yes | Yes | Yes | Yes |
| Delete tasks | Yes | Yes | Yes | — |
| Create, edit & archive suppliers | Yes | Yes | Yes | — |
| View, preview, upload & archive supplier documents | Yes | Yes | Yes | — |
| Upload gallery images | Yes | Yes | Yes | Yes |
| Manage / delete gallery images & access budget | Yes | Yes | Yes | — |
| Edit wedding details | Yes | Yes | — | — |
| Invite & manage team members | Any role | Planner & Member only | — | — |
| Delete wedding | Yes | — | — | — |

Role management enforces hierarchy checks (`WeddingRolePermissions.CanManageTargetRole`) and **last-owner protection** so a wedding can never be left without an `Owner`.

### REST APIs
| Route Prefix | Purpose |
| --- | --- |
| `api/auth` | Register, login, fetch current user (`GET me`), and forgot/reset password |
| `api/account` & `api/users/{userId}/avatar` | Update profile/bio, email (with JWT refresh), password, and S3 avatar upload/delete/stream |
| `api/Wedding` | Create wedding (assigns `Owner`), list user weddings, get/update/delete wedding |
| `api/weddings/{weddingId}/members` | List collaborators, direct-add existing user, update roles, remove members |
| `api/weddings/{weddingId}/invitations` | List pending invitations, create email-locked invite, resend (rotate token), revoke |
| `api/invitations` | Public `GET preview?token=...` and authenticated email-locked `POST accept` |
| `api/weddings/{weddingId}/tasks` | List, get, create, update/complete, and delete checklist tasks |
| `api/weddings/{weddingId}/suppliers` | List active/archived suppliers, view details (including read-only archived), create, update, soft-archive |
| `api/weddings/{weddingId}/suppliers/{supplierId}/documents` | List, upload, stream/download, and soft-archive supplier documents |
| `api/weddings/{weddingId}/images` | List, stream, upload, update/replace, and delete wedding gallery images in S3 |
| `api/weddings/{weddingId}/budget` & `api/weddings/{weddingId}/expenses` | Manage planned budget, expenses, and installment schedules (`ManageBudget`) |

### Supplier Pipeline, Document Vault & In-App Preview
- Track vendors across pipeline stages (**Researching → Quoted → Booked**), filter by active/archived state or stage, and open a dedicated **Supplier Details** view (`/weddings/:weddingId/suppliers/:supplierId`) with inline editing and quick status updates.
- Upload categorized documents (`Contract`, `Invoice`, `Receipt`, `Proposal`, `Other`).
- **In-app Document Preview Modal:** Fetches protected files via authenticated `HttpClient` `Blob` requests and renders PDFs inline (`<iframe>`), images (`<img>`), or a download fallback for unsupported formats—revoking temporary `ObjectURL`s on close/destroy.
- **Read-only Archived Suppliers:** Archived suppliers remain inspectable (including previewing and downloading their active documents) while all edits, uploads, and document deletions are blocked at both UI and API layers.

### AWS S3 Integration
- Abstracted behind `IFileStorage` (`S3FileStorage`) so application services never depend directly on `IAmazonS3`.
- Uses isolated key prefixes per resource (`suppliers/{supplierId}/documents/...`, `users/{userId}/avatar/...`, `weddings/{weddingId}/images/...`), validates wedding/supplier ownership before streaming files, and performs **compensating S3 deletes** if saving metadata to PostgreSQL fails.

---

## 6. Engineering Decisions & Trade-offs

1. **Layered Architecture over Minimal APIs / Fat Controllers**
   - *Decision:* Separate `Domain`, `Application`, `Infraestructure`, and `Api` projects with explicit interfaces (`IFileStorage`, repository interfaces).
   - *Trade-off:* More files, DTOs, and mapping code upfront, in exchange for clear boundaries, isolated business rules, and infrastructure adapters (such as S3 or EF Core) that can be swapped or mocked without touching domain logic.

2. **DB-Backed Per-Request Policy Authorization over Static JWT Role Claims**
   - *Decision:* Keep the JWT lightweight (`UserId`, `Email`, `Name`) and resolve per-wedding roles dynamically in `WeddingPermissionHandler`.
   - *Trade-off:* Adds one indexed `WeddingUsers` lookup per protected request instead of zero-DB claim checks, but cleanly supports users belonging to multiple weddings with different roles and ensures role changes or removals take effect immediately without waiting for token expiration.

3. **Private S3 + API-Proxied Streaming over Public Buckets or Presigned URLs**
   - *Decision:* Keep the S3 bucket private and stream supplier documents and user avatars through authorized API endpoints (`File(stream, contentType)`).
   - *Trade-off:* Binary payloads pass through the API server (increasing server bandwidth/memory usage for large files), but every single download enforces wedding membership and `ViewSupplierDocuments` authorization, and private URLs cannot be leaked or cached beyond authorization.

4. **Soft-Archiving & Compensating Cleanup over Hard Deletes / Distributed Transactions**
   - *Decision:* Suppliers and supplier documents use soft-archiving (`IsArchived`, `ArchivedAt`), and `SupplierDocumentService` / `AccountService` delete newly uploaded S3 objects if the subsequent PostgreSQL `SaveChangesAsync` fails.
   - *Trade-off:* Requires filtering `IsArchived` carefully on queries (`includeArchived` opt-in for read-only viewing), but preserves historical vendor records and prevents orphaned S3 files without the complexity of distributed transaction coordinators.

5. **Mirrored Frontend Permission Matrix (`WeddingPermissionService`)**
   - *Decision:* Mirror `WeddingRolePermissions` in Angular to hide/disable restricted routes and controls (such as Budget or Document Vault for `Member`s).
   - *Trade-off:* Permission definitions exist in two places (`WeddingRolePermissions.cs` and `wedding-permission.service.ts`), while backend policies remain the authoritative security boundary.

---

## 7. Running Locally

### Option A: Docker Compose (Full Stack)

#### Prerequisites
- [Docker Desktop](https://www.docker.com/products/docker-desktop/) (with Docker Compose v2)
- An AWS S3 bucket + IAM credentials (with `PutObject`, `GetObject`, `DeleteObject`)

#### 1. Configure Environment Variables
Copy `.env.example` to `.env` (gitignored) and fill in your PostgreSQL password, a 32+ character `JWT_KEY`, your AWS S3 credentials/bucket, and (optionally) Gmail SMTP credentials for `noreply.wedpilot@gmail.com` (`EMAIL_PROVIDER=Smtp`, `EMAIL_SMTP_USERNAME=noreply.wedpilot@gmail.com`, `EMAIL_SMTP_PASSWORD=<16-char Google App Password>`). With `EMAIL_PROVIDER=Console`, reset and invite links are logged to the `api` container output.

```bash
cp .env.example .env
```

#### 2. Build & Start All Containers
```bash
docker compose up --build
```
- `db` (`postgres:16-alpine`) stores data in the `postgres_data` named volume and waits until `pg_isready` passes.
- `api` (`.NET 10`) connects to `db:5432`, automatically applies EF Core migrations (`RUN_MIGRATIONS=true`), and accesses AWS S3 over HTTPS.
- `web` (`Angular 21` + `Nginx`) serves the production SPA at `http://localhost:8080` (or `WEB_PORT` in `.env`) and proxies `/api/*` requests to `http://api:8080`.

To stop the containers while keeping database data:
```bash
docker compose down
```

---

### Option B: Manual Local Development

#### Prerequisites
- [.NET 10 SDK](https://dotnet.microsoft.com/)
- [Node.js & npm](https://nodejs.org/)
- PostgreSQL (e.g., via Docker: `docker run --name weddingmanager-pg -e POSTGRES_PASSWORD=postgres -e POSTGRES_DB=WeddingManager -p 5432:5432 -d postgres:16`)
- An AWS S3 bucket + IAM credentials (with `PutObject`, `GetObject`, `DeleteObject`)

#### 1. Configure Backend Secrets
Create `backend/WeddingManager.Api/appsettings.Development.json` (gitignored) with your local PostgreSQL, JWT, and AWS settings:

```json
{
  "ConnectionStrings": {
    "DefaultConnection": "Host=localhost;Port=5432;Database=WeddingManager;Username=postgres;Password=postgres"
  },
  "Jwt": {
    "Key": "replace-with-a-long-random-secret-at-least-32-chars",
    "Issuer": "WeddingManager",
    "Audience": "WeddingManager.Web"
  },
  "AWS": {
    "Profile": "default",
    "Region": "us-east-1",
    "BucketName": "your-private-s3-bucket"
  },
  "App": {
    "FrontendUrl": "http://localhost:4200"
  },
  "Email": {
    "Provider": "Console",
    "FromAddress": "noreply.wedpilot@gmail.com",
    "FromName": "WedPilot",
    "SmtpHost": "smtp.gmail.com",
    "SmtpPort": 587
  }
}
```
> For real Gmail SMTP delivery locally or on Render, set `Email:Provider` to `"Smtp"`, `Email:SmtpUsername` to `"noreply.wedpilot@gmail.com"`, and `Email:SmtpPassword` to your 16-character Google App Password (never commit secrets).

#### 2. Apply Migrations & Start the API
```bash
dotnet ef database update --project backend/WeddingManager.Infraestructure --startup-project backend/WeddingManager.Api
dotnet run --project backend/WeddingManager.Api
```
The API listens on `http://localhost:5056` / `https://localhost:7131` (with CORS configured for `http://localhost:4200`).

#### 3. Start the Angular Frontend & Run Tests
```bash
cd frontend/WeddingManager.Web
npm install
npm start
```
To run the Vitest unit test suite:
```bash
npm test -- --watch=false
```

---

## 8. Current Status & Roadmap

This is an **active, ongoing project**.

- **Working end-to-end (Backend + Frontend):**
  - JWT registration/login, forgot/reset password, persistent sessions, and `/account` profile/avatar/email/password management
  - Multi-wedding workspaces with 4-role per-wedding authorization (`Owner`, `Partner`, `Planner`, `Member`) and Warm Editorial UI (**WedPilot**)
  - **Overview** dashboard (live countdown, completion KPIs, upcoming tasks, recent suppliers, and budget snapshot)
  - **Wedding Tasks** checklist (optional due dates, modal composer, starter checklist)
  - **Suppliers** directory & **Supplier Details** (categories, pipeline status, archived read-only mode, S3 **Document Vault** with in-app PDF/image preview)
  - **People** directory (email-locked invitations, copyable invite links, pending invite resend/revoke, role updates, removals) & **Wedding Settings**
  - **Transactional Email** (`IEmailSender` with Gmail SMTP via MailKit + `ConsoleEmailSender` local fallback)
  - **Wedding Gallery** (Instagram-style photo grid, category filters, S3 upload/replace/delete, and split lightbox viewer)
  - **Budget, Expenses & Installments** (planned budget, donut progress, auto-split installments with live status recalculation, and upcoming payment tracker)
  - **Containerized Full-Stack Setup** (`docker-compose.yml`, `.env.example`, multi-stage `.NET 10` & `Angular 21 + Nginx` Dockerfiles, and PostgreSQL persistence)
- **Planned:**
  - **Gallery social interactions** (emoji reactions & comments on photos)
  - **Automated backend test suite** (unit & integration tests for services and authorization handlers)
