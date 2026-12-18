# Plan: WedPilot Rebrand, Transactional Email, Forgot/Reset Password & Email-Locked Wedding Invitations

> **Execution Note**: Read `AGENTS.md` and `PROJECT_CONTEXT.md` first before exploring other files. Only read files directly relevant to each step.

---

## 0. Workspace Rules & Guardrails

1. **Preserve quirky existing names** — keep `WeddingManager.Infraestructure`, `SuppierController.cs`, `IweddingTaskRepository.cs`, and internal `WeddingManager.*` project/solution/namespace names unchanged.
2. **DTO placement** — place all new backend DTOs in `backend/WeddingManager.Application/DTOs/`.
3. **Keep `PROJECT_CONTEXT.md` current** — update `PROJECT_CONTEXT.md` (and `README.md`) concisely before finishing to reflect the **WedPilot** rebrand, new entities/migrations, new endpoints, frontend routes, and email configuration.
4. **Never commit secrets** — SMTP credentials (`Email:SmtpPassword`) and `.env` / `appsettings.Development.json` must remain gitignored.

---

## 1. Phase 1 — Rebrand Product UI & Docs to `WedPilot`

Replace user-facing **Vow & Venue** branding with **WedPilot** across the Angular templates and documentation (internal project/solution names remain `WeddingManager`).

### Frontend Templates to Update
1. `frontend/WeddingManager.Web/src/index.html` (line 5):
   - `<title>Vow &amp; Venue — Wedding Planning</title>` → `<title>WedPilot — Wedding Planning</title>`
2. `frontend/WeddingManager.Web/src/app/features/account/account.html` (line 10):
   - `<span>Vow &amp; Venue</span>` → `<span>WedPilot</span>`
3. `frontend/WeddingManager.Web/src/app/features/auth/login/login.html` (lines 10 & 68):
   - `<span>Vow &amp; Venue</span>` → `<span>WedPilot</span>`
   - `New to Vow &amp; Venue?` → `New to WedPilot?`
4. `frontend/WeddingManager.Web/src/app/features/auth/register/register.html` (line 10):
   - `<span>Vow &amp; Venue</span>` → `<span>WedPilot</span>`
5. `frontend/WeddingManager.Web/src/app/features/wedding/components/wedding-hub/wedding-hub.html` (line 10):
   - `<span>Vow &amp; Venue</span>` → `<span>WedPilot</span>`
6. `frontend/WeddingManager.Web/src/app/features/wedding/components/wedding-shell/wedding-shell.html` (lines 23 & 41):
   - `<span>Vow &amp; Venue</span>` → `<span>WedPilot</span>` (both desktop sidebar and mobile drawer)

> **Do NOT touch** `frontend/WeddingManager.Web/src/app/features/wedding-tasks/services/wedding-task.spec.ts` (`'Choose vows playlist'` is task fixture data, not branding).

### Docs to Update
- `README.md`: update title/branding references from **Vow & Venue** to **WedPilot** (noting internal `WeddingManager` codebase/solution naming).
- `PROJECT_CONTEXT.md`: update Section 1 product branding (`WeddingManager` / **WedPilot**).

---

## 2. Phase 2 — Shared Transactional Email (`IEmailSender` + Gmail SMTP)

Both **Forgot/Reset Password** and **Wedding Invitations** share one email pipeline. The sender address is **`noreply.wedpilot@gmail.com`** via **Gmail SMTP** (`smtp.gmail.com:587` with STARTTLS + a 16-character Google App Password) in production, and a console logger in local development when SMTP credentials aren't configured.

### Configuration Strategy (No DB Storage for Sender Address)
- `noreply.wedpilot@gmail.com` and its SMTP App Password live in **configuration / environment variables** (not in PostgreSQL):
  - **Local dev (`dotnet run`)**: `backend/WeddingManager.Api/appsettings.Development.json` (gitignored) — optionally `"Provider": "Console"` to log links in the terminal instead of sending real emails.
  - **Docker Compose**: `.env` (gitignored) mapped via `docker-compose.yml` (`Email__Provider`, `Email__FromAddress`, `Email__FromName`, `Email__SmtpHost`, `Email__SmtpPort`, `Email__SmtpUsername`, `Email__SmtpPassword`, `App__FrontendUrl`).
  - **Render (`api` Web Service)**: Render Environment Variables.
- Add safe defaults/placeholders to `.env.example` and `docker-compose.yml` (`APP_FRONTEND_URL`, `Email__*`), with `Email__FromAddress` defaulting to `noreply.wedpilot@gmail.com` and `Email__FromName` defaulting to `WedPilot`.

### Backend Implementation
1. **Install NuGet package**:
   - Add `MailKit` to `backend/WeddingManager.Infraestructure/WeddingManager.Infraestructure.csproj`.
2. **Application interface** — `backend/WeddingManager.Application/Interfaces/IEmailSender.cs`:
   ```csharp
   namespace WeddingManager.Application.Interfaces;

   public interface IEmailSender
   {
       Task SendAsync(
           string toEmail,
           string subject,
           string htmlBody,
           string plainTextBody,
           CancellationToken cancellationToken = default);
   }
   ```
3. **Infrastructure email classes** under `backend/WeddingManager.Infraestructure/Email/`:
   - `EmailSettings.cs`:
     - `Provider` (`"Console"` | `"Smtp"`, default `"Console"`)
     - `FromAddress` (default `"noreply.wedpilot@gmail.com"`)
     - `FromName` (default `"WedPilot"`)
     - `SmtpHost` (default `"smtp.gmail.com"`)
     - `SmtpPort` (default `587`)
     - `SmtpUsername` (e.g. `"noreply.wedpilot@gmail.com"`)
     - `SmtpPassword` (16-char Google App Password)
   - `SmtpEmailSender.cs`:
     - Uses `MailKit.Net.Smtp.SmtpClient` and `MimeKit.MimeMessage` (`BodyBuilder` with both `HtmlBody` and `TextBody`).
     - Connects with `SecureSocketOptions.StartTls`, authenticates with `SmtpUsername` / `SmtpPassword`, sends, and disconnects cleanly.
   - `ConsoleEmailSender.cs`:
     - Logs `To`, `Subject`, and `plainTextBody` (which includes the raw `/reset-password?token=...` or `/invite?token=...` URL) via `ILogger<ConsoleEmailSender>`.
4. **Frontend base URL config**:
   - Read `App:FrontendUrl` (default `"http://localhost:4200"` locally; `"http://localhost:8080"` in `docker-compose.yml`; `"https://<your-web>.onrender.com"` on Render), trimming any trailing `/`.
5. **DI registration in `backend/WeddingManager.Api/Program.cs`**:
   - Bind `EmailSettings` from `builder.Configuration.GetSection("Email")`.
   - Register `IEmailSender` as `SmtpEmailSender` when `Provider` equals `"Smtp"` (case-insensitive) and `SmtpUsername` + `SmtpPassword` are non-empty; otherwise fall back to `ConsoleEmailSender`.

---

## 3. Phase 3 — Forgot / Reset Password

*(Note: Authenticated password change `PUT api/account/password` on `/account` already exists and remains unchanged.)*

### Backend

1. **Domain entity** — `backend/WeddingManager.Domain/Entities/PasswordResetToken.cs`:
   - `Id` (`Guid`)
   - `UserId` (`Guid`)
   - `TokenHash` (`string`, max 64 chars — uppercase/lowercase SHA-256 hex)
   - `CreatedAt` (`DateTime`)
   - `ExpiresAt` (`DateTime`)
   - `UsedAt` (`DateTime?`)
   - Navigation: `User` (`User`)

2. **EF Core configuration** — `backend/WeddingManager.Infraestructure/Persistence/AppDbContext.cs`:
   - `public DbSet<PasswordResetToken> PasswordResetTokens { get; set; }`
   - Unique index on `TokenHash`, index on `UserId`, `TokenHash` max length `64`.
   - `HasOne(t => t.User).WithMany().HasForeignKey(t => t.UserId).OnDelete(DeleteBehavior.Cascade)`.

3. **Repository**:
   - `backend/WeddingManager.Application/Interfaces/IPasswordResetTokenRepository.cs`
   - `backend/WeddingManager.Infraestructure/Repositories/PasswordResetTokenRepository.cs`
   - Methods: `AddAsync`, `GetByTokenHashAsync` (includes `User`), `InvalidateActiveTokensForUserAsync(Guid userId)` (marks any unused, unexpired tokens for that user with `UsedAt = DateTime.UtcNow`), `SaveChangesAsync`.

4. **DTOs** — `backend/WeddingManager.Application/DTOs/AuthDtos.cs` (or `PasswordResetDtos.cs`):
   - `ForgotPasswordRequestDto { string Email }`
   - `ResetPasswordRequestDto { string Token, string NewPassword }`

5. **Service logic** — `backend/WeddingManager.Application/Services/AuthService.cs`:
   - Inject `IPasswordResetTokenRepository`, `IEmailSender`, and `IConfiguration` (for `App:FrontendUrl`).
   - **`ForgotPasswordAsync(ForgotPasswordRequestDto dto)`**:
     - Validate `dto.Email` is not blank; normalize (`Trim().ToLowerInvariant()`).
     - Look up user by email. **If user does not exist, return immediately without throwing** (prevents email enumeration).
     - Call `InvalidateActiveTokensForUserAsync(user.Id)`.
     - Generate a 32-byte cryptographically random URL-safe token (`WebEncoders.Base64UrlEncode(RandomNumberGenerator.GetBytes(32))` or URL-safe Base64), compute its SHA-256 hex hash, and save `PasswordResetToken` with `ExpiresAt = DateTime.UtcNow.AddMinutes(30)`.
     - Build link `${FrontendUrl}/reset-password?token={rawToken}`.
     - Send **WedPilot** password-reset email via `IEmailSender`.
   - **`ResetPasswordAsync(ResetPasswordRequestDto dto)`**:
     - Validate `dto.Token` is non-empty and `dto.NewPassword` is at least 6 characters (matching `RegisterAsync`).
     - Compute SHA-256 hash of `dto.Token`, load `PasswordResetToken` (with `User`).
     - Verify token exists, `UsedAt == null`, and `ExpiresAt > DateTime.UtcNow` (throw `ArgumentException("Invalid or expired password reset link.")` on failure).
     - Hash `dto.NewPassword` with `_passwordHasher.HashPassword(token.User, dto.NewPassword)`, update `token.User.PasswordHash`, set `token.UsedAt = DateTime.UtcNow`, and save.

6. **Controller endpoints** — `backend/WeddingManager.Api/Controllers/AuthController.cs`:
   - `[HttpPost("forgot-password")]`: returns `200 OK` with `{ message = "If an account with that email exists, a password reset link has been sent." }` (return `400 BadRequest` only if email is empty/malformed).
   - `[HttpPost("reset-password")]`: returns `200 OK` with `{ message = "Your password has been reset. You can now sign in." }`, or `400 BadRequest` on invalid/expired token or weak password.

### Frontend

1. **`AuthService`** (`frontend/WeddingManager.Web/src/app/core/auth/auth.service.ts`) & `auth.models.ts`:
   - Add `forgotPassword(email: string): Observable<{ message: string }>`
   - Add `resetPassword(token: string, newPassword: string): Observable<{ message: string }>`
2. **New standalone components** (Warm Editorial styling matching `LoginComponent` / `RegisterComponent`):
   - `frontend/WeddingManager.Web/src/app/features/auth/forgot-password/forgot-password.ts` (+ `.html`, `.css`):
     - Email form, generic confirmation banner after submit, back-to-login link.
   - `frontend/WeddingManager.Web/src/app/features/auth/reset-password/reset-password.ts` (+ `.html`, `.css`):
     - Reads `token` from `ActivatedRoute.snapshot.queryParamMap.get('token')`.
     - New password + confirm password form (min 6 chars + match validator), calls `resetPassword`, shows confirmation + link/redirect to `/login`.
     - Handles missing/invalid/expired token cleanly with a link back to `/forgot-password`.
3. **Routes & Login link**:
   - `app.routes.ts`: add `{ path: 'forgot-password', component: ForgotPasswordComponent, canActivate: [guestGuard] }` and `{ path: 'reset-password', component: ResetPasswordComponent, canActivate: [guestGuard] }`.
   - `login.html`: add a **"Forgot password?"** link to `/forgot-password`.

---

## 4. Phase 4 — Email-Locked Wedding Invitations

### Core Behavior
- Inviters (Owner / Partner, governed by `WeddingPolicies.ManageMembers` and `WeddingRolePermissions.CanManageTargetRole`) enter an email and select a role.
- Works whether the recipient **already has a WedPilot account or not**.
- Acceptance is **strictly email-locked**: the signed-in (or newly registered) user's email must match the invited `Email` (case-insensitive).
- Backend generates a 32-byte random token, stores **only its SHA-256 hash**, emails `${FrontendUrl}/invite?token={rawToken}`, and returns `InviteUrl` to the inviter so they can also **Copy Invite Link** (e.g., to send via WhatsApp).
- **Resilient email delivery**: If SMTP fails temporarily during `CreateInvitationAsync` or `ResendInvitationAsync`, log a warning, keep the saved invitation, and return `EmailDelivered = false` alongside `InviteUrl` so the inviter still gets a copyable link instead of losing the invite.

### Backend

1. **Domain entity** — `backend/WeddingManager.Domain/Entities/WeddingInvitation.cs`:
   - `Id` (`Guid`)
   - `WeddingId` (`Guid`)
   - `Email` (`string`, normalized lowercase)
   - `Role` (`WeddingRole`)
   - `InvitedByUserId` (`Guid`)
   - `TokenHash` (`string`, max 64 chars)
   - `CreatedAt` (`DateTime`)
   - `ExpiresAt` (`DateTime`)
   - `AcceptedAt` (`DateTime?`)
   - `RevokedAt` (`DateTime?`)
   - Navigations: `Wedding` (`Wedding`), `InvitedByUser` (`User`)

2. **EF Core configuration** — `AppDbContext.cs`:
   - `public DbSet<WeddingInvitation> WeddingInvitations { get; set; }`
   - `Email` max length `256`, `TokenHash` max length `64`.
   - Unique index on `TokenHash`; index on `(WeddingId, Email)`.
   - `HasOne(i => i.Wedding).WithMany().HasForeignKey(i => i.WeddingId).OnDelete(DeleteBehavior.Cascade)`.
   - `HasOne(i => i.InvitedByUser).WithMany().HasForeignKey(i => i.InvitedByUserId).OnDelete(DeleteBehavior.Restrict)`.

3. **EF Core Migration**:
   - Create a single migration covering Phases 3 & 4:
     `dotnet ef migrations add AddPasswordResetAndWeddingInvitations --project backend/WeddingManager.Infraestructure --startup-project backend/WeddingManager.Api`

4. **Repository**:
   - `backend/WeddingManager.Application/Interfaces/IWeddingInvitationRepository.cs`
   - `backend/WeddingManager.Infraestructure/Repositories/WeddingInvitationRepository.cs`
   - Methods:
     - `GetPendingByWeddingIdAsync(Guid weddingId)` (where `AcceptedAt == null && RevokedAt == null && ExpiresAt > now`, ordered newest first, includes `InvitedByUser`)
     - `GetActiveByWeddingAndEmailAsync(Guid weddingId, string normalizedEmail)`
     - `GetByIdAndWeddingIdAsync(Guid invitationId, Guid weddingId)` (includes `Wedding` & `InvitedByUser`)
     - `GetByTokenHashAsync(string tokenHash)` (includes `Wedding` & `InvitedByUser`)
     - `AddAsync`, `SaveChangesAsync`

5. **DTOs** — `backend/WeddingManager.Application/DTOs/WeddingInvitationDtos.cs`:
   - `CreateWeddingInvitationDto { string Email, WeddingRole Role }`
   - `WeddingInvitationDto { Guid Id, Guid WeddingId, string Email, WeddingRole Role, string InvitedByName, DateTime CreatedAt, DateTime ExpiresAt, string? InviteUrl, bool? EmailDelivered }`
   - `InvitationPreviewDto { string WeddingName, string InviterName, string InvitedEmail, WeddingRole Role, DateTime ExpiresAt, string Status, bool HasExistingAccount }`
     - `Status` values: `"Pending"`, `"Accepted"`, `"Revoked"`, `"Expired"`
   - `AcceptInvitationRequestDto { string Token }`
   - `AcceptInvitationResponseDto { Guid WeddingId, WeddingRole Role }`

6. **Service** — `backend/WeddingManager.Application/Services/WeddingInvitationService.cs`:
   - **`GetPendingInvitationsAsync(Guid weddingId)`**: returns active pending `WeddingInvitationDto` list (`InviteUrl = null`).
   - **`CreateInvitationAsync(Guid weddingId, Guid actorUserId, CreateWeddingInvitationDto dto)`**:
     - Validate email & `Enum.IsDefined(dto.Role)`.
     - Verify actor membership & `WeddingRolePermissions.CanManageTargetRole(actor.Role, dto.Role)` (throw `UnauthorizedAccessException` otherwise).
     - Normalize email; check if a user with that email is already a `WeddingUser` of `weddingId` → throw `InvalidOperationException("User is already a member of this wedding.")`.
     - Check `GetActiveByWeddingAndEmailAsync(weddingId, normalizedEmail)` → if present, throw `InvalidOperationException("An active invitation already exists for this email. Use Resend instead.")`.
     - Generate 32-byte CSPRNG URL-safe token, store SHA-256 hex hash, `ExpiresAt = DateTime.UtcNow.AddDays(7)`.
     - Build `inviteUrl = $"{frontendUrl}/invite?token={rawToken}"`.
     - Try sending **WedPilot** invite email via `IEmailSender` (catch exceptions, log warning, set `emailDelivered = false` on failure, `true` on success).
     - Return `WeddingInvitationDto` with `InviteUrl` and `EmailDelivered`.
   - **`ResendInvitationAsync(Guid weddingId, Guid invitationId, Guid actorUserId)`**:
     - Load invitation (`KeyNotFoundException` if missing); verify `AcceptedAt == null && RevokedAt == null` (`InvalidOperationException` otherwise).
     - Verify actor membership & `WeddingRolePermissions.CanManageTargetRole(actor.Role, invitation.Role)`.
     - Rotate `TokenHash` with a fresh 32-byte CSPRNG token and reset `ExpiresAt = DateTime.UtcNow.AddDays(7)`.
     - Save, send email (catching SMTP failure as `emailDelivered = false`), and return `WeddingInvitationDto` with the new `InviteUrl` and `EmailDelivered`.
   - **`RevokeInvitationAsync(Guid weddingId, Guid invitationId, Guid actorUserId)`**:
     - Load invitation; verify `AcceptedAt == null && RevokedAt == null`.
     - Verify actor membership & `WeddingRolePermissions.CanManageTargetRole(actor.Role, invitation.Role)`.
     - Set `RevokedAt = DateTime.UtcNow` and save.
   - **`PreviewInvitationAsync(string token)`**:
     - Hash `token`; look up via `GetByTokenHashAsync` (`KeyNotFoundException` if missing).
     - Compute `Status` (`Accepted` if `AcceptedAt != null`, `Revoked` if `RevokedAt != null`, `Expired` if `ExpiresAt <= DateTime.UtcNow`, else `Pending`).
     - Check `_userRepository.EmailExistsAsync(invitation.Email)` → `HasExistingAccount`.
     - Return `InvitationPreviewDto`.
   - **`AcceptInvitationAsync(string token, Guid userId)`**:
     - Hash `token`; look up via `GetByTokenHashAsync` (`KeyNotFoundException` if missing).
     - Verify `AcceptedAt == null`, `RevokedAt == null`, and `ExpiresAt > DateTime.UtcNow` (`InvalidOperationException` with clear status message otherwise).
     - Load `user` via `_userRepository.GetByIdAsync(userId)` (`KeyNotFoundException` if missing).
     - **Enforce email lock**: if `!string.Equals(user.Email, invitation.Email, StringComparison.OrdinalIgnoreCase)`, throw `UnauthorizedAccessException("This invitation was sent to a different email address.")`.
     - Check existing `WeddingUser` membership: if already a member, throw `InvalidOperationException("You are already a member of this wedding.")`.
     - Add `WeddingUser { UserId = user.Id, WeddingId = invitation.WeddingId, Role = invitation.Role, JoinedAt = DateTime.UtcNow }` and set `invitation.AcceptedAt = DateTime.UtcNow`, then save.
     - Return `AcceptInvitationResponseDto { WeddingId = invitation.WeddingId, Role = invitation.Role }`.

7. **Controllers**:
   - `backend/WeddingManager.Api/Controllers/WeddingInvitationController.cs`:
     - `[Authorize]`, `[ApiController]`, `[Route("api/weddings/{weddingId:guid}/invitations")]`, `[Authorize(Policy = WeddingPolicies.ManageMembers)]`
     - `GET` → list pending invitations
     - `POST` → create invitation (`200 OK`, `400`, `403`, `409` on duplicate member/invite)
     - `POST {invitationId:guid}/resend` → rotate token & resend
     - `DELETE {invitationId:guid}` → revoke invitation (`204 NoContent`)
   - `backend/WeddingManager.Api/Controllers/InvitationController.cs`:
     - `[ApiController]`, `[Route("api/invitations")]`
     - `[AllowAnonymous] [HttpGet("preview")]` (`[FromQuery] string token`) → `200 OK` (`InvitationPreviewDto`) or `404`
     - `[Authorize] [HttpPost("accept")]` (`[FromBody] AcceptInvitationRequestDto dto`) → `200 OK` (`AcceptInvitationResponseDto`), `403` on email mismatch, `400`/`404` on invalid/expired/revoked/already-accepted
   - Register `IPasswordResetTokenRepository`, `IWeddingInvitationRepository`, `WeddingInvitationService` in `Program.cs`.
   - Keep `WeddingMemberController` intact for backwards compatibility (existing `GET/PUT/DELETE` member routes remain active).

### Frontend

1. **Models & Service**:
   - Create `frontend/WeddingManager.Web/src/app/features/wedding/models/wedding-invitation.ts`
   - Create `frontend/WeddingManager.Web/src/app/features/wedding/services/wedding-invitation.ts` (`WeddingInvitationService`):
     - `getPendingInvitations(weddingId)`
     - `createInvitation(weddingId, payload)`
     - `resendInvitation(weddingId, invitationId)`
     - `revokeInvitation(weddingId, invitationId)`
     - `previewInvitation(token)`
     - `acceptInvitation(token)`

2. **Public/Mixed-State Route `/invite`** (`app.routes.ts`):
   - Add `{ path: 'invite', component: InviteAcceptComponent }` **without** `authGuard` or `guestGuard` (must be accessible both logged-out and logged-in).
   - Create `frontend/WeddingManager.Web/src/app/features/auth/invite-accept/invite-accept.ts` (+ `.html`, `.css`):
     - Reads `?token=` from `ActivatedRoute`.
     - Calls `previewInvitation(token)`.
     - Handles all 4 states cleanly:
       1. **Invalid / Expired / Revoked / Already Accepted**: editorial status message + link to `/weddings` or `/login`.
       2. **Logged in & `currentUser.email.toLowerCase() === preview.invitedEmail.toLowerCase()`**: primary button **"Accept & Open Wedding"** → calls `acceptInvitation(token)` → navigates to `/weddings/${res.weddingId}/overview`.
       3. **Logged in & email mismatch**: displays *"Signed in as `currentUser.email`, but this invitation is for `preview.invitedEmail`"* + **"Sign out & switch account"** button (calls `authService.logout(false)` so the user stays on `/invite?token=...` and immediately sees the sign-in/sign-up options).
       4. **Logged out**:
          - If `preview.hasExistingAccount`: primary CTA **"Sign in to accept"** → `/login` with `queryParams: { inviteToken: token, email: preview.invitedEmail }`, plus secondary link to register.
          - If `!preview.hasExistingAccount`: primary CTA **"Create account & join"** → `/register` with `queryParams: { inviteToken: token, email: preview.invitedEmail }`, plus secondary **"Already have an account? Sign in"** link.

3. **Update `LoginComponent` & `RegisterComponent`**:
   - Read optional `inviteToken` and `email` query params.
   - Pre-fill `email` control when `email` query param is present.
   - On `RegisterComponent`, when `inviteToken` is present, display an invitation context banner and lock/readonly the `email` input so the created account matches the email-locked invitation.
   - Preserve `inviteToken` & `email` when navigating between `/login` and `/register`.
   - After successful `authService.login(...)` or `authService.register(...)`:
     - If `inviteToken` is present, call `invitationService.acceptInvitation(inviteToken)`:
       - On success → navigate to `/weddings/${res.weddingId}/overview`.
       - On error → navigate to `/invite` with `{ queryParams: { token: inviteToken } }` so the user sees the exact reason (e.g., mismatch/expired) while staying logged in.

4. **Update `WeddingPeopleComponent`** (`frontend/WeddingManager.Web/src/app/features/wedding/components/wedding-people/wedding-people.ts` & `.html` & `.css`):
   - Switch `inviteMember()` from `memberService.addMember(...)` to `invitationService.createInvitation(...)`.
   - After creating or resending an invitation, display a prominent **Invite Link Ready** banner with a **"Copy Link"** button (`navigator.clipboard.writeText(inviteUrl)`) and a clear note if `emailDelivered === false` (*"Invite created—email delivery isn't configured or failed, share the link manually"*).
   - Load and display a **Pending Invitations** list (visible to `canManageMembers()`) showing: invited email, role badge, invited-by name, expiry date, **Resend** button, and **Revoke** button.

---

## 5. Phase 5 — Verification, Tests & Documentation

1. **Backend verification**:
   - Ensure EF Core migration `AddPasswordResetAndWeddingInvitations` builds cleanly.
   - `dotnet build backend/backend.slnx` (`0` errors).
   - Test with local PostgreSQL or Docker (`RUN_MIGRATIONS=true`) to verify migration applies cleanly and `ConsoleEmailSender` prints both `/reset-password?token=...` and `/invite?token=...` links.
2. **Frontend unit tests & production build**:
   - Add/update Vitest specs for:
     - `AuthService` (`forgotPassword`, `resetPassword`)
     - `WeddingInvitationService` (`getPendingInvitations`, `createInvitation`, `resendInvitation`, `revokeInvitation`, `previewInvitation`, `acceptInvitation`)
   - Run `npm test -- --watch=false` and `npm run build` in `frontend/WeddingManager.Web`.
3. **Update docs**:
   - Update `PROJECT_CONTEXT.md` (WedPilot brand, new entities/migration, new endpoints, new frontend routes/services).
   - Update `README.md` (WedPilot branding, Gmail SMTP env vars for `noreply.wedpilot@gmail.com`, updated Auth/People feature descriptions).
4. **End-to-end manual checklist** (to report to the user):
   - Register/Login branding says **WedPilot**.
   - Forgot Password → Reset Password works end-to-end.
   - Invite an unregistered email → open `/invite?token=...` → Create account & join → lands in wedding with assigned role.
   - Invite an existing user → accept while logged in (matching email) and verify email-mismatch block when signed in as another user.
   - Copy Invite Link, Resend (old token invalidated), and Revoke all work from `/weddings/:weddingId/people`.
