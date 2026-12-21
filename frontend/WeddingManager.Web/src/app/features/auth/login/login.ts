import { HttpErrorResponse } from '@angular/common/http';
import { ChangeDetectorRef, Component, inject } from '@angular/core';
import { FormControl, FormGroup, ReactiveFormsModule, Validators } from '@angular/forms';
import { ActivatedRoute, Router, RouterLink } from '@angular/router';
import { AuthService } from '../../../core/auth/auth.service';
import { extractLocalizedApiErrorMessage } from '../../../core/errors/api-error';
import { I18nService } from '../../../core/i18n/i18n.service';
import { TranslatePipe } from '../../../core/i18n/translate.pipe';
import { LanguageSwitcherComponent } from '../../../shared/components/language-switcher/language-switcher';
import { WeddingInvitationService } from '../../wedding/services/wedding-invitation';

/** Sign-in page component backed by `AuthService.login`, with optional invite pass-through. */
@Component({
  selector: 'app-login',
  imports: [ReactiveFormsModule, RouterLink, TranslatePipe, LanguageSwitcherComponent],
  templateUrl: './login.html',
  styleUrl: './login.css',
})
export class LoginComponent {
  private readonly authService = inject(AuthService);
  private readonly i18n = inject(I18nService);
  private readonly invitationService = inject(WeddingInvitationService);
  private readonly route = inject(ActivatedRoute);
  private readonly router = inject(Router);
  private readonly changeDetector = inject(ChangeDetectorRef);

  readonly inviteToken = this.route.snapshot.queryParamMap.get('inviteToken')?.trim() ?? '';
  readonly invitedEmail = this.route.snapshot.queryParamMap.get('email')?.trim() ?? '';
  readonly joinCode = this.route.snapshot.queryParamMap.get('joinCode')?.trim() ?? '';

  readonly loginForm = new FormGroup({
    email: new FormControl(this.invitedEmail, {
      nonNullable: true,
      validators: [Validators.required, Validators.email],
    }),
    password: new FormControl('', {
      nonNullable: true,
      validators: [Validators.required],
    }),
  });

  isSubmitting = false;
  errorMessage = '';

  /** Submits user credentials and accepts a pending invitation if `inviteToken` is present. */
  onSubmit(): void {
    if (this.loginForm.invalid) {
      this.loginForm.markAllAsTouched();
      return;
    }

    this.isSubmitting = true;
    this.errorMessage = '';
    this.authService.login(this.loginForm.getRawValue()).subscribe({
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
        if (err instanceof HttpErrorResponse && err.status === 401) {
          this.errorMessage = this.i18n.t('errors.codes.unauthorized');
        } else {
          this.errorMessage = extractLocalizedApiErrorMessage(
            err,
            this.i18n,
            'auth.login.errorFallback',
          );
        }
        this.changeDetector.markForCheck();
      },
    });
  }
}
