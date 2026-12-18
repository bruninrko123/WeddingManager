import { HttpErrorResponse } from '@angular/common/http';
import { ChangeDetectorRef, Component, inject } from '@angular/core';
import {
  AbstractControl,
  FormControl,
  FormGroup,
  ReactiveFormsModule,
  ValidationErrors,
  Validators,
} from '@angular/forms';
import { ActivatedRoute, RouterLink } from '@angular/router';
import { AuthService } from '../../../core/auth/auth.service';

function passwordsMatchValidator(control: AbstractControl): ValidationErrors | null {
  const newPassword = control.get('newPassword')?.value;
  const confirmPassword = control.get('confirmPassword')?.value;
  if (!newPassword || !confirmPassword) {
    return null;
  }
  return newPassword === confirmPassword ? null : { passwordMismatch: true };
}

/** Password reset completion page reading `?token=` from the email link. */
@Component({
  selector: 'app-reset-password',
  imports: [ReactiveFormsModule, RouterLink],
  templateUrl: './reset-password.html',
  styleUrl: './reset-password.css',
})
export class ResetPasswordComponent {
  private readonly authService = inject(AuthService);
  private readonly route = inject(ActivatedRoute);
  private readonly changeDetector = inject(ChangeDetectorRef);

  readonly token = this.route.snapshot.queryParamMap.get('token')?.trim() ?? '';

  readonly form = new FormGroup(
    {
      newPassword: new FormControl('', {
        nonNullable: true,
        validators: [Validators.required, Validators.minLength(6)],
      }),
      confirmPassword: new FormControl('', {
        nonNullable: true,
        validators: [Validators.required],
      }),
    },
    { validators: passwordsMatchValidator },
  );

  isSubmitting = false;
  isCompleted = false;
  errorMessage = '';
  successMessage = '';

  onSubmit(): void {
    if (!this.token) {
      this.errorMessage = 'This password reset link is missing a token.';
      return;
    }

    if (this.form.invalid) {
      this.form.markAllAsTouched();
      return;
    }

    this.isSubmitting = true;
    this.errorMessage = '';
    this.successMessage = '';

    const { newPassword } = this.form.getRawValue();
    this.authService.resetPassword(this.token, newPassword).subscribe({
      next: (res) => {
        this.isSubmitting = false;
        this.isCompleted = true;
        this.successMessage =
          res.message || 'Your password has been reset. You can now sign in.';
        this.changeDetector.markForCheck();
      },
      error: (err: unknown) => {
        this.isSubmitting = false;
        if (err instanceof HttpErrorResponse && typeof err.error === 'string' && err.error) {
          this.errorMessage = err.error;
        } else {
          this.errorMessage = 'This password reset link is invalid or has expired.';
        }
        this.changeDetector.markForCheck();
      },
    });
  }
}
