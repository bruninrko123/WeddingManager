import { HttpErrorResponse } from '@angular/common/http';
import { ChangeDetectorRef, Component, inject } from '@angular/core';
import { FormControl, FormGroup, ReactiveFormsModule, Validators } from '@angular/forms';
import { Router, RouterLink } from '@angular/router';
import { AuthService } from '../../../core/auth/auth.service';

/** Account registration page component backed by `AuthService.register`. */
@Component({
  selector: 'app-register',
  imports: [ReactiveFormsModule, RouterLink],
  templateUrl: './register.html',
  styleUrl: '../login/login.css',
})
export class RegisterComponent {
  private readonly authService = inject(AuthService);
  private readonly router = inject(Router);
  private readonly changeDetector = inject(ChangeDetectorRef);

  readonly registerForm = new FormGroup({
    name: new FormControl('', { nonNullable: true, validators: [Validators.required] }),
    email: new FormControl('', {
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

  /** Creates the account, starts an authenticated session, and opens the weddings hub. */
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
          this.isSubmitting = false;
          void this.router.navigate(['/weddings']);
        },
        error: (err: unknown) => {
          this.isSubmitting = false;
          if (err instanceof HttpErrorResponse && typeof err.error === 'string' && err.error) {
            this.errorMessage = err.error;
          } else {
            this.errorMessage = 'We could not create your account. Please try again.';
          }
          this.changeDetector.markForCheck();
        },
      });
  }
}
