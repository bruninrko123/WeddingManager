import { ChangeDetectorRef, Component, inject } from '@angular/core';
import { FormControl, FormGroup, ReactiveFormsModule, Validators } from '@angular/forms';
import { ActivatedRoute, Router, RouterLink } from '@angular/router';
import { AuthService } from '../../../core/auth/auth.service';
import { extractApiErrorMessage } from '../../../core/errors/api-error';
import { WeddingInvitationService } from '../../wedding/services/wedding-invitation';

/** Account registration page component backed by `AuthService.register`, with optional invite pass-through. */
@Component({
  selector: 'app-register',
  imports: [ReactiveFormsModule, RouterLink],
  templateUrl: './register.html',
  styleUrl: '../login/login.css',
})
export class RegisterComponent {
  private readonly authService = inject(AuthService);
  private readonly invitationService = inject(WeddingInvitationService);
  private readonly route = inject(ActivatedRoute);
  private readonly router = inject(Router);
  private readonly changeDetector = inject(ChangeDetectorRef);

  readonly inviteToken = this.route.snapshot.queryParamMap.get('inviteToken')?.trim() ?? '';
  readonly invitedEmail = this.route.snapshot.queryParamMap.get('email')?.trim() ?? '';
  readonly joinCode = this.route.snapshot.queryParamMap.get('joinCode')?.trim() ?? '';
  readonly isEmailLocked = Boolean(this.inviteToken && this.invitedEmail);

  readonly registerForm = new FormGroup({
    name: new FormControl('', { nonNullable: true, validators: [Validators.required] }),
    email: new FormControl(this.invitedEmail, {
      nonNullable: true,
      validators: [Validators.required, Validators.email],
    }),
    password: new FormControl('', {
      nonNullable: true,
      validators: [Validators.required, Validators.minLength(6)],
    }),
  });

  isSubmitting = false;
  errorMessage = '';

  /** Creates the account, starts an authenticated session, and accepts an invite if present. */
  onSubmit(): void {
    if (this.registerForm.invalid) {
      this.registerForm.markAllAsTouched();
      return;
    }

    const raw = this.registerForm.getRawValue();
    this.isSubmitting = true;
    this.errorMessage = '';
    this.authService
      .register({
        name: raw.name.trim(),
        email: raw.email.trim(),
        password: raw.password,
      })
      .subscribe({
        next: () => {
          if (!this.inviteToken) {
            this.isSubmitting = false;
            if (this.joinCode) {
              void this.router.navigate(['/join'], {
                queryParams: { code: this.joinCode, submit: '1' },
              });
              return;
            }
            void this.router.navigate(['/weddings']);
            return;
          }

          this.invitationService.acceptInvitation(this.inviteToken).subscribe({
            next: (res) => {
              this.isSubmitting = false;
              void this.router.navigate(['/weddings', res.weddingId, 'overview']);
            },
            error: () => {
              this.isSubmitting = false;
              void this.router.navigate(['/invite'], {
                queryParams: { token: this.inviteToken },
              });
            },
          });
        },
        error: (err: unknown) => {
          this.isSubmitting = false;
          this.errorMessage = extractApiErrorMessage(
            err,
            'We could not create your account. Please try again.',
          );
          this.changeDetector.markForCheck();
        },
      });
  }
}
