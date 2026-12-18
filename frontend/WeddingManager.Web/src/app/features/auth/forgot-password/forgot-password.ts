import { HttpErrorResponse } from '@angular/common/http';
import { ChangeDetectorRef, Component, inject } from '@angular/core';
import { FormControl, FormGroup, ReactiveFormsModule, Validators } from '@angular/forms';
import { RouterLink } from '@angular/router';
import { AuthService } from '../../../core/auth/auth.service';

/** Forgot-password request page backed by `AuthService.forgotPassword`. */
@Component({
  selector: 'app-forgot-password',
  imports: [ReactiveFormsModule, RouterLink],
  templateUrl: './forgot-password.html',
  styleUrl: './forgot-password.css',
})
export class ForgotPasswordComponent {
  private readonly authService = inject(AuthService);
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
      next: (res) => {
        this.isSubmitting = false;
        this.confirmationMessage =
          res.message ||
          'If an account with that email exists, a password reset link has been sent.';
        this.changeDetector.markForCheck();
      },
      error: (err: unknown) => {
        this.isSubmitting = false;
        if (err instanceof HttpErrorResponse && typeof err.error === 'string' && err.error) {
          this.errorMessage = err.error;
        } else {
          this.errorMessage = 'We could not process your request right now. Please try again.';
        }
        this.changeDetector.markForCheck();
      },
    });
  }
}
