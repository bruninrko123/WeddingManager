# WeddingManager (`casamento manager`) — Project Context

> Living summary of architecture, implemented features, and current status. Keep concise and update whenever entities, migrations, endpoints, frontend features, or known issues change.

## 1. Overview & Tech Stack

- **Product**: WeddingManager (frontend UI branded **WedPilot**) — multi-user wedding planning web app.
- **Backend**: .NET 10 (`net10.0`) ASP.NET Core Web API (`backend/backend.slnx`), Clean Architecture (`Domain` → `Application` ← `Infraestructure` ← `Api`), PostgreSQL + EF Core 10 (`Npgsql`), AWS S3 (`AWSSDK.S3`), MailKit (`SmtpEmailSender` / `ConsoleEmailSender`), HS256 JWT Bearer auth + ASP.NET Core Policy-Based Authorization.
- **Frontend**: Angular 21 (`frontend/WeddingManager.Web`), standalone components, signals, Reactive Forms, Vitest.
- **Theme**: Warm Editorial palette (`#F8F6F2` paper, `#FFFFFF` surfaces, `#EAE3D9` sidebar, `#34332F` espresso ink, `#8C7058` bronze accent, `#567365` sage, `#A67B43` amber, `#B5534A` terracotta) + `DM Serif Display` & `Inter` typography + local editorial imagery under `public/images/` (`hero-wedding.jpg`, `people-rings.jpg`).
- **Local URLs & Config**:
  - Backend: `http://localhost:5056` / `https://localhost:7131` (CORS policy `AngularPolicy` allows `http://localhost:4200`).
  - Frontend: `http://localhost:4200` (`environment.development.ts` → `apiUrl: 'http://localhost:5056'`; `environment.ts` → `apiUrl: ''`).
  - Secrets/connection strings live in gitignored `backend/WeddingManager.Api/appsettings.Development.json` (`ConnectionStrings:DefaultConnection`, `AWS` options + `AWS:BucketName`, `Jwt:Key`/`Issuer`/`Audience`, optional `Email` SMTP overrides). Non-secret defaults (`App:FrontendUrl`, `Email:Provider=Console`, `Email:FromAddress=noreply.wedpilot@gmail.com`) live in `appsettings.json`.
- **Docker Compose**: `docker-compose.yml` + `.env.example` orchestrate `db` (`postgres:16-alpine` with `postgres_data` volume & `pg_isready` healthcheck), `api` (`backend/Dockerfile`, multi-stage .NET 10 on internal HTTP `8080` or `PORT` with `DISABLE_HTTPS_REDIRECTION`, `RUN_MIGRATIONS`, `App__FrontendUrl`, and `Email__*` env vars), and `web` (`frontend/WeddingManager.Web/Dockerfile` + `nginx.conf` template, multi-stage Angular 21 → `nginx:alpine` on `${WEB_PORT:-8080}:80` with `${PORT}`/`${API_URL}` envsubst, SPA fallback, `/api/` reverse proxy, and `client_max_body_size 15m`); AWS S3 remains in AWS.

## 2. Repository Map & Architecture

### `backend/WeddingManager.Domain`
- **Entities**:
  - `Wedding` (`Id`, `Name`, `WeddingDate: DateOnly`, `Location`, `PlannedBudget: decimal?`, `ShareLinkCode?`, `ShareLinkEnabled`, `ShareLinkUpdatedAt?`, navs `WeddingTasks`, `WeddingUsers`, `WeddingImages`, `Expenses`, `JoinRequests`)
  - `WeddingTask` (`Id`, `Title`, `Description`, `DueDate: DateOnly?`, `IsCompleted`, `WeddingId`)
  - `User` (`Id`, `Name`, `Email`, `PasswordHash`, `Bio`, `ProfileImageKey`, `CreatedAt`, nav `WeddingUsers`)
  - `WeddingUser` (composite key `UserId + WeddingId`, `Role: WeddingRole`, `JoinedAt`)
  - `Supplier` (`Id`, `WeddingId`, `Name`, `Email`, `PhoneNumber`, `Description`, `Status: SupplierStatus`, `Category: SupplierCategory`, `CreatedAt`, `IsArchived`, `ArchivedAt`, `Archive()`, nav `SupplierDocuments`)
  - `SupplierDocument` (`Id`, `SupplierId`, `FileName`, `StorageKey`, `DocumentType?`, `UploadedAt`, `IsArchived`, `ArchivedAt`, `Archive()`)
  - `WeddingImage` (`Id`, `WeddingId`, `UploadedByUserId`, `FileName`, `StorageKey`, `ContentType`, `Category: WeddingImageCategory`, `Caption?`, `UploadedAt`)
  - `Expense` (`Id`, `WeddingId`, `SupplierId?`, `Title`, `Category: ExpenseType`, `TotalAmount`, `Status: ExpenseStatus`, `DueDate: DateOnly?`, `PaidDate: DateOnly?`, `Notes?`, `CreatedAt`, `RecalculateStatusFromInstallments()`, nav `Installments`)
  - `ExpenseInstallment` (`Id`, `ExpenseId`, `InstallmentNumber`, `Amount`, `DueDate: DateOnly`, `IsPaid`, `PaidDate: DateOnly?`, `Notes?`)
  - `PasswordResetToken` (`Id`, `UserId`, `TokenHash` SHA-256 hex, `CreatedAt`, `ExpiresAt`, `UsedAt?`, nav `User`)
  - `WeddingInvitation` (`Id`, `WeddingId`, `Email`, `Role: WeddingRole`, `InvitedByUserId`, `TokenHash` SHA-256 hex, `CreatedAt`, `ExpiresAt`, `AcceptedAt?`, `RevokedAt?`, navs `Wedding`, `InvitedByUser`)
  - `WeddingJoinRequest` (`Id`, `WeddingId`, `UserId`, `Status: JoinRequestStatus`, `RequestedAt`, `ReviewedAt?`, `ReviewedByUserId?`, `AssignedRole: WeddingRole?`, navs `Wedding`, `User`, `ReviewedByUser`)
- **Enums**:
  - `WeddingRole`: `Owner = 1`, `Partner = 2`, `Planner = 3`, `Member = 4`
  - `JoinRequestStatus`: `Pending = 1`, `Approved = 2`, `Rejected = 3`
  - `WeddingPermission`: `ViewWedding`, `EditWeddingDetails`, `DeleteWedding`, `ManageTasks`, `DeleteTasks`, `ViewSuppliers`, `ManageSuppliers`, `ViewSupplierDocuments`, `ManageSupplierDocuments`, `UploadImages`, `ManageImages`, `ManageBudget`, `ManageMembers`
  - `SupplierStatus`: `Researching = 1`, `Quoted = 2`, `Booked = 3`
  - `SupplierCategory`: `Venue = 1`, `Catering = 2`, `Photography = 3`, `FloralsAndDecor = 4`, `MusicAndDj = 5`, `AttireAndBeauty = 6`, `Planning = 7`, `Transport = 8`, `Other = 9`
  - `DocumentType`: `Contract = 1`, `Invoice = 2`, `Receipt = 3`, `Proposal = 4`, `Other = 5`
  - `WeddingImageCategory`: `Ceremony = 1`, `Reception = 2`, `Venue = 3`, `Inspiration = 4`, `Other = 5`
  - `ExpenseStatus`: `Pending = 1`, `PartiallyPaid = 2`, `Paid = 3`, `Overdue = 4`, `Cancelled = 5`
  - `ExpenseType`: `Venue = 1`, `Decoration = 2`, `Food = 3`, `Photography = 4`, `Service = 5`, `Other = 6`
- **Security**:
  - `Security/WeddingRolePermissions.cs`: 4-role permission matrix (`HasPermission`, `CanManageTargetRole`: `Owner` manages any role; `Partner` manages `Planner`/`Member` only).

### `backend/WeddingManager.Application`
- **Interfaces**: `IUserRepository`, `IPasswordResetTokenRepository`, `IWeddingInvitationRepository`, `IWeddingJoinRequestRepository`, `IWeddingUserRepository`, `IWeddingRepository` (includes `AddWithOwnerAsync`, `GetAllByUserIdAsync`, `GetByShareLinkCodeAsync`), `IWeddingTaskRepository` (`IweddingTaskRepository.cs`), `ISupplierRepository`, `ISupplierDocumentRepository`, `IWeddingImageRepository`, `IExpenseRepository`, `IFileStorage`, `IEmailSender`, `IEmailTemplate`, `IEmailTemplateLoader`, `IEmailTemplateRenderer`, `ITokenService`, `IPasswordHasherService`, `IRequestDiagnostics`, `IApplicationErrorStore`.
- **Exceptions & Diagnostics**: `Exceptions/` (`AppException`, `NotFoundException`, `ConflictException`, `ForbiddenException`, `UnauthorizedException`, `ValidationException`), `Diagnostics/` (`DiagnosticEvent`, `RequestDiagnosticCollector` — scoped, thread-safe, 50-event cap, immutable metadata snapshots with secret redaction).
- **Options, Email & Security**: `Options/AppSettings.cs` (`FrontendUrl` normalization), `Email/PasswordResetEmailTemplate.cs`, `Email/WeddingInvitationEmailTemplate.cs`, `Security/TokenSecurityHelper.cs` (CSPRNG URL-safe token + SHA-256 hex hashing).
- **Services** *(all 11 instrumented with `IRequestDiagnostics`)*:
  - `AuthService` (register, login, `me`, forgot/reset password with 30-min single-use tokens), `AccountService`, `WeddingMemberService`, `WeddingInvitationService` *(email-locked 7-day wedding invitations, resilient email delivery with copyable link fallback, resend token rotation, revoke, preview, accept)*, `WeddingJoinLinkService` *(Owner-only reusable shareable invite link enable/rotate/disable, anonymous preview, authenticated request-to-join with zero access until approval, Owner-only approve/reject queue)*, `WeddingService`, `WeddingTaskService`, `SupplierService`, `SupplierDocumentService`
  - `WeddingImageService` *(private S3 upload/update/delete/stream with per-image `ManageImages` or uploader check and compensating S3 cleanup)*
  - `BudgetService` *(planned budget, expense CRUD, auto-split & custom installment schedules, live totals, and automatic parent status recalculation on installment toggle)*
- **DTOs** (`backend/WeddingManager.Application/DTOs/`):
  - Diagnostics: `ErrorDiagnosticsDtos.cs` (`DiagnosticEventDto`, `ApplicationErrorRecordDto`)
  - Email: `EmailDtos.cs` (`RenderedEmailDto`)
  - Invitations & Join Links: `WeddingInvitationDtos.cs` (`CreateWeddingInvitationDto`, `WeddingInvitationDto`, `InvitationPreviewDto`, `AcceptInvitationRequestDto`, `AcceptInvitationResponseDto`), `WeddingJoinLinkDtos.cs` (`WeddingShareLinkDto`, `ShareLinkPreviewDto`, `SubmitJoinRequestDto`, `JoinRequestSubmissionDto`, `WeddingJoinRequestDto`, `ApproveJoinRequestDto`)
  - Auth & Account: `AuthDtos.cs` (includes `ForgotPasswordRequestDto`, `ResetPasswordRequestDto`), `AccountDtos.cs`
  - Members: `WeddingMemberDtos.cs`
  - Weddings: `CreateWeddingDto`, `UpdateWeddingDto`, `WeddingResponseDto` (`WeddingResponse.Dto.cs`)
  - Tasks: `CreateWeddingTaskDto`, `UpdateWeddingTaskDto`, `TaskResponseDto` (`TaskResponse.Dto.cs` — nullable `DueDate`)
  - Suppliers: `CreateSupplierDto`, `UpdateSupplierDto`, `SupplierResponseDto` (all include `Status` + `Category`)
  - Documents/Storage: `SupplierDocumentDto`, `StoredFile`
  - Gallery: `WeddingImageDtos.cs` (`WeddingImageResponseDto`)
  - Budget: `BudgetDtos.cs` (`UpdatePlannedBudgetDto`, `ExpenseInstallmentInputDto`, `CreateExpenseDto`, `UpdateExpenseDto`, `ToggleInstallmentDto`, `ExpenseInstallmentDto`, `ExpenseDto`, `UpcomingInstallmentDto`, `BudgetSummaryDto`)

### `backend/WeddingManager.Infraestructure` *(note spelling)*
- `Persistence/AppDbContext.cs`: DbSets for `Users` (unique index on `Email`), `Weddings` (`PlannedBudget` numeric(18,2), `ShareLinkCode` max 64 unique index, `ShareLinkEnabled`, `ShareLinkUpdatedAt`), `WeddingTasks`, `WeddingUsers` (default `Role = Member`, sentinel `0`), `Suppliers` (default `Status = Researching`, `Category = Other`, sentinels `0`), `SupplierDocuments`, `WeddingImages` (default `Category = Other`, sentinel `0`, index on `(WeddingId, UploadedAt)`), `Expenses` (default `Status = Pending`, sentinel `0`, `SetNull` on `Supplier`, `Cascade` on `Wedding`), `ExpenseInstallments` (`Cascade` on `Expense`), `PasswordResetTokens` (unique `TokenHash`, `Cascade` on `User`), `WeddingInvitations` (unique `TokenHash`, index on `(WeddingId, Email)`, `Cascade` on `Wedding`, `Restrict` on `InvitedByUser`), `WeddingJoinRequests` (default `Status = Pending`, sentinel `0`, filtered unique index on `(WeddingId, UserId)` where `"Status" = 1`, index on `(WeddingId, Status, RequestedAt)`, `Cascade` on `Wedding`/`User`, `Restrict` on `ReviewedByUser`), `ApplicationErrors` (unique `ErrorId`, indexed `TraceId`, `OccurredAt`, `ErrorCode`, `UserId`, `jsonb` `DiagnosticsJson`). The 6 enum `.HasSentinel((EnumType)0)` configurations silence EF Core `Model.Validation[20601]` startup warnings without changing defaults.
- `Diagnostics/`: `ApplicationError`, `ApplicationErrorStore` (independent short-lived `AppDbContext`, 5s timeout, best-effort persistence + inline secret sanitization).
- `Email/`: `EmailSettings.cs`, `SmtpEmailSender.cs` (MailKit STARTTLS), `ConsoleEmailSender.cs` (local console logger fallback), `EmbeddedEmailTemplateLoader.cs`, `EmailTemplateRenderer.cs`, and embedded `Templates/` (`_layout.html`, `password-reset.html`/`.txt`, `wedding-invitation.html`/`.txt`).
- `Repositories/`: `UserRepository`, `PasswordResetTokenRepository`, `WeddingInvitationRepository`, `WeddingJoinRequestRepository`, `WeddingUserRepository`, `WeddingRepository`, `WeddingTaskRepository`, `SupplierRepository`, `SupplierDocumentRepository`, `WeddingImageRepository`, `ExpenseRepository`.
- `Security/`: `PasswordHasherService`, `JwtTokenService`.
- `Storage/S3FileStorage.cs`: `IFileStorage` implementation.
- `Migrations/`: `InitialCreate`, `ChangeWeddingDateToDateOnly`, `AddWeddingTasks`, `AddUserWeddingRelationship`, `AddSuppliersAndDocuments`, `AddAuthRolesAndSupplierStatus`, `AddUserProfileFields`, `MakeTaskDueDateNullableAndAddSupplierCategory`, `AddWeddingGalleryImages`, `AddBudgetExpensesAndInstallments`, `AddPasswordResetAndWeddingInvitations`, `AddApplicationErrorTracking`, `AddWeddingShareLinkAndJoinRequests`.

### `backend/WeddingManager.Api`
- `Program.cs`: `AddProblemDetails`, `AddExceptionHandler<T>` (`ApplicationExceptionHandler`, `InfrastructureExceptionHandler`, `GlobalExceptionHandler`), `UseExceptionHandler` (with .NET 10 `SuppressDiagnosticsCallback`), `UseStatusCodePages`, CORS (`AngularPolicy`), OpenAPI (dev), Npgsql `AppDbContext` (`Scoped` context + `Singleton` options for `ApplicationErrorStore`), AWS S3, `AddHttpContextAccessor`, JWT Bearer auth, Policy-Based Authorization (1 policy per `WeddingPermission` backed by `WeddingPermissionHandler`), DI registrations (including scoped `IRequestDiagnostics` and singleton `IApplicationErrorStore`), `GET /health`, dynamic `PORT` binding, plus optional `RUN_MIGRATIONS` startup migration and `DISABLE_HTTPS_REDIRECTION` env flags for container HTTP mode behind Nginx/Render.
- `Exceptions/Handlers/`: `ExceptionHandlingHelper.cs` (shared `ProblemDetails` + CORS header preservation), `ApplicationExceptionHandler.cs`, `InfrastructureExceptionHandler.cs` (AWS S3, PostgreSQL/EF Core, MailKit SMTP), `GlobalExceptionHandler.cs`.
- **Controllers & Endpoints** (all delegate `AppException`, infrastructure, and unhandled exceptions to the `IExceptionHandler` / `ProblemDetails` pipeline):
  - `AuthController` (`api/auth`): `POST register`, `POST login`, `GET me`, `POST forgot-password`, `POST reset-password`
  - `AccountController` (`[Authorize]`): `PUT api/account/profile`, `PUT api/account/email`, `PUT api/account/password`, `POST/DELETE api/account/avatar`, `GET api/users/{userId:guid}/avatar`
  - `WeddingMemberController` (`api/weddings/{weddingId:guid}/members`): `GET`, `POST`, `PUT {userId}`, `DELETE {userId}`
  - `WeddingInvitationController` (`api/weddings/{weddingId:guid}/invitations`, `ManageMembers`): `GET`, `POST`, `POST {invitationId:guid}/resend`, `DELETE {invitationId:guid}`
  - `InvitationController` (`api/invitations`): `[AllowAnonymous] GET preview?token=`, `[Authorize] POST accept`
  - `WeddingShareLinkController` (`api/weddings/{weddingId:guid}/share-link`, `ManageMembers` + Owner-only in service): `GET`, `POST` (enable/rotate), `DELETE` (disable)
  - `WeddingJoinRequestController` (`api/weddings/{weddingId:guid}/join-requests`, `ManageMembers` + Owner-only in service): `GET`, `POST {requestId:guid}/approve`, `POST {requestId:guid}/reject`
  - `JoinLinkController` (`api/join-links`): `[AllowAnonymous] GET preview?code=`, `[Authorize] POST request`
  - `WeddingController` (`api/Wedding`): `POST CreateWedding`, `GET GetAllWeddings`, `GET GetWeddingById/{id}`, `PUT UpdateWedding/{id}`, `DELETE DeleteWedding/{id}`
  - `WeddingTaskController` (`api/weddings/{weddingId}/tasks`): `GET`s, `POST`, `PUT`, `DELETE`
  - `WeddingImageController` (`api/weddings/{weddingId:guid}/images`): `GET` (optional `?category=`), `GET {imageId}/content`, `POST upload`, `PUT {imageId}`, `DELETE {imageId}`
  - `SupplierController` (file: `SuppierController.cs`, route: `api/weddings/{weddingId:guid}/suppliers`): `GET GetAllSuppliers`/`GetArchivedSuppliers`/`{supplierId:guid}`, `POST CreateSupplier`, `PUT {supplierId:guid}`, `DELETE {supplierId:guid}`
  - `SupplierDocumentController` (`api/weddings/{weddingId:guid}/suppliers/{supplierId:guid}/documents`): `GET`/`download`/`POST`/`DELETE`
  - `BudgetController` (`api/weddings/{weddingId:guid}/budget`, `ManageBudget`): `GET`, `PUT`
  - `ExpenseController` (`api/weddings/{weddingId:guid}/expenses`, `ManageBudget`): `POST`, `PUT {expenseId}`, `DELETE {expenseId}`, `PATCH {expenseId}/installments/{installmentId}/toggle`

### `backend/WeddingManager.Tests`
- xUnit suite (`net10.0`, EF Core InMemory, `WebApplicationFactory<Program>` — 48 tests) covering `RequestDiagnosticCollectorTests`, `ApplicationExceptionHandlerTests`, `InfrastructureExceptionHandlerTests`, `GlobalExceptionHandlerTests`, `ServiceExceptionMappingTests`, `ServiceDiagnosticsTests`, `EfCoreModelValidationTests` (asserts zero `20601` warnings and no pending model changes), shared `WeddingManagerApiFactory`, `ApiExceptionPipelineIntegrationTests`, `AuthAndWeddingLifecycleIntegrationTests`, `RolesInvitationsAndMembersIntegrationTests`, `ShareLinkAndJoinRequestsIntegrationTests`, and `TasksSuppliersAndBudgetIntegrationTests`.

### `frontend/WeddingManager.Web`
- Warm Editorial theme in `src/styles.css` (includes shared `.section-link`, `.section-muted`/`.section-empty`, `.progress-track`/`.progress-fill`, `.donut-*`/`.ring-*`, and `.task-check` utilities) + `src/index.html` (`DM Serif Display`, `Inter`, local images `public/images/hero-wedding.jpg` & `people-rings.jpg`, global `prefers-reduced-motion`). `src/app/app.routes.ts` lazy-loads all feature routes via `loadComponent` (initial bundle well under `500 kB`, all component CSS under `4 kB`). `angular.json` disables LMDB disk caching on OneDrive (`cli.cache.enabled: false`) and build-time Google Fonts inlining (`optimization.fonts: false`) so offline/OneDrive builds succeed while browsers load fonts normally.
- `src/app/core/auth/` & `src/app/core/account/`: `AuthService` (includes `forgotPassword`, `resetPassword`), `authInterceptor`, `authGuard`/`guestGuard`/`weddingPermissionGuard`, `WeddingPermissionService`, `AccountService`, `UserAvatarService`, `UserAvatarComponent`.
- `src/app/core/errors/`: `api-error.ts` (`extractApiError`, `extractApiErrorMessage` for RFC 9457 `ProblemDetails`, `ValidationProblemDetails`, legacy strings, and safe `5xx` `Reference: <errorId>` messaging), `http-error.interceptor.ts` (`SKIP_GLOBAL_ERROR_TOAST`, registered after `authInterceptor` in `app.config.ts` for cross-cutting `5xx`/`403`/network telemetry & toasts; see `docs/ADR_ANGULAR_HTTP_ERROR_INTERCEPTOR.md`), `error-notification.service.ts`, `error-toast.component.ts` (rendered in `App`), `api-error.spec.ts`, and `http-error.interceptor.spec.ts`.
- `src/app/features/auth/` & `account/`: `LoginComponent` (with Forgot password link + `inviteToken`/`joinCode` pass-through), `RegisterComponent` (with `inviteToken`/`joinCode` pass-through + email-locked input), `ForgotPasswordComponent` (`/forgot-password`), `ResetPasswordComponent` (`/reset-password`), `InviteAcceptComponent` (`/invite`), `JoinLinkComponent` (`/join`), `AccountComponent`.
- `src/app/features/wedding/`: `WeddingContextService` (includes live `openTaskCount` badge), `WeddingService`, `WeddingMemberService`, `WeddingInvitationService`, `WeddingJoinLinkService`, `WeddingImageService` (authenticated Blob cache), `BudgetService`, `WeddingHubComponent`, `WeddingShellComponent` (`~232px` sidebar with interlocking-rings SVG, inline SVG nav icons, live open-task badge, mobile drawer), `WeddingOverviewComponent` (split editorial hero, live ticking countdown, progress bar, permission-aware quick actions, live Budget Overview donut card, upcoming tasks, recent suppliers), `WeddingPeopleComponent` (Owner-only Shareable Invite Link card + Join Requests approval queue with role selector, email-locked invite form, copyable Invite Link Ready banner, Pending Invitations list with Resend/Revoke, and member directory), `WeddingGalleryComponent` (Instagram-style 4:5 grid, category pills, multi-photo upload modal, split lightbox with edit/replace/delete & keyboard nav), `WeddingBudgetComponent` (donut KPI card, planned budget editor, upcoming installments tracker, category/status filters, expandable installment schedules, one-time/N-installment auto-split modal), `WeddingSettingsComponent` (2-column details + honest `Owner`-only `Delete Wedding` Danger Zone).
- `src/app/features/wedding-tasks/`: `WeddingTaskManager` (full-width divider checklist, optional `DueDate`, modal composer, `?compose=1` support, starter checklist), `WeddingTaskService`.
- `src/app/features/suppliers/`: `SupplierManagerComponent` (divider rows, `SupplierCategory` icons & filter, status & archive filters, `?compose=1` modal), `SupplierFormComponent`, `SupplierDetailComponent` (de-cluttered divider sections + Documents Vault), `DocumentPreviewModalComponent`, `SupplierService`, `SupplierDocumentService`.

## 3. Current Status ("Where We Are")

- **Working end-to-end (BE + FE)**: Auth (register, login, forgot/reset password), My Account (profile, bio, S3 avatar, email/password), 4-role per-wedding authorization, Email-Locked Wedding Invitations (`/invite?token=...`, copyable link, resend, revoke), Shareable Invite Link + Owner Approval (`/join?code=...`, enable/rotate/disable, zero access before approval, Owner-only approve/reject queue with role selection), Wedding Hub & Warm Editorial Sidebar Workspace (**WedPilot**), Overview Dashboard (live countdown, tasks, suppliers, budget donut), Wedding Tasks (optional due date + modal composer), Suppliers & Supplier Details (categories, status pipeline, archived read-only viewing, S3 document vault & preview), People directory, Instagram-style Wedding Gallery (S3 upload/stream/edit/replace/delete + split lightbox), Budget, Expenses & Installments (planned budget, auto-split installments, live status recalculation, upcoming installments tracker), 2-column Wedding Settings, and standardized RFC 9457 `ProblemDetails` + PostgreSQL `ApplicationErrors` diagnostic tracking.

## 4. Known Gaps, Bugs & Technical Debt

- **Automated backend test suite**: `backend/WeddingManager.Tests` (xUnit, 48 tests) covers `RequestDiagnosticCollector`, the `IExceptionHandler` pipeline, service exception/diagnostic mapping, EF Core model/sentinel validation, and `WebApplicationFactory<Program>` integration tests for exception/CORS/status codes, auth/wedding lifecycle, role permissions/invitations/last-owner protection, shareable invite links/join-request approval workflow, tasks, suppliers (including archived read-only enforcement), and budget/expenses/installments. PostgreSQL-backed repository integration tests remain optional incremental work.
- **Naming/repo quirks (preserve unless asked to refactor)**: `WeddingManager.Infraestructure`, `SuppierController.cs`, `IweddingTaskRepository.cs`, and large tracked `project-structure.txt`.

## 5. Maintenance Guidelines

- Read this file at session start instead of scanning the full repo.
- Keep it concise and update affected sections whenever you add/change entities, migrations, DI wiring, endpoints, frontend features, or resolve items in Section 4.
