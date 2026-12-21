import { ChangeDetectorRef, Component, inject } from '@angular/core';
import { FormControl, FormGroup, ReactiveFormsModule, Validators } from '@angular/forms';
import { RouterLink } from '@angular/router';
import { AuthService } from '../../../core/auth/auth.service';
import { extractLocalizedApiErrorMessage } from '../../../core/errors/api-error';
import { I18nService } from '../../../core/i18n/i18n.service';
import { TranslatePipe } from '../../../core/i18n/translate.pipe';
import { LanguageSwitcherComponent } from '../../../shared/components/language-switcher/language-switcher';

/** Forgot-password request page backed by `AuthService.forgotPassword`. */
@Component({
  selector: 'app-forgot-password',
  imports: [ReactiveFormsModule, RouterLink, TranslatePipe, LanguageSwitcherComponent],
  templateUrl: './forgot-password.html',
  styleUrl: './forgot-password.css',
})
export class ForgotPasswordComponent {
  private readonly authService = inject(AuthService);
  private readonly i18n = inject(I18nService);
  private readonly changeDetector = inject(ChangeDetectorRef);

  readonly form = new FormGroup({
    email: new FormControl('', {
      nonNullable: true,
      validators: [Validators.required, Validators.email],
    }),
  });

  isSubmitting = false;
  errorMessage = '';
  confirmationMessage = '';

  onSubmit(): void {
    if (this.form.invalid) {
      this.form.markAllAsTouched();
      return;
    }

    this.isSubmitting = true;
    this.errorMessage = '';
    this.confirmationMessage = '';

    const email = this.form.controls.email.getRawValue().trim();
    this.authService.forgotPassword(email).subscribe({
      next: () => {
        this.isSubmitting = false;
        this.confirmationMessage = this.i18n.t('auth.forgot.successMessage');
        this.changeDetector.markForCheck();
      },
      error: (err: unknown) => {
        this.isSubmitting = false;
        this.errorMessage = extractLocalizedApiErrorMessage(
          err,
          this.i18n,
          'auth.forgot.errorFallback',
        );
        this.changeDetector.markForCheck();
      },
    });
  }
}
