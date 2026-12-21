import { Location } from '@angular/common';
import { ChangeDetectorRef, Component, OnInit, inject, signal } from '@angular/core';
import {
  AbstractControl,
  FormControl,
  FormGroup,
  ReactiveFormsModule,
  ValidationErrors,
  Validators,
} from '@angular/forms';
import { Router, RouterLink } from '@angular/router';
import { AccountService } from '../../core/account/account.service';
import { UserAvatarService } from '../../core/account/user-avatar.service';
import { AuthService } from '../../core/auth/auth.service';
import { extractLocalizedApiErrorMessage } from '../../core/errors/api-error';
import { I18nService } from '../../core/i18n/i18n.service';
import { AppLanguage, SUPPORTED_LANGUAGES } from '../../core/i18n/i18n.types';
import { TranslatePipe } from '../../core/i18n/translate.pipe';
import { LanguageSwitcherComponent } from '../../shared/components/language-switcher/language-switcher';
import { UserAvatarComponent } from '../../shared/components/user-avatar/user-avatar';
import { WeddingContextService } from '../wedding/services/wedding-context.service';

const ALLOWED_AVATAR_TYPES = new Set(['image/jpeg', 'image/png', 'image/webp', 'image/gif']);
const MAX_AVATAR_BYTES = 5 * 1024 * 1024;

function passwordsMatchValidator(group: AbstractControl): ValidationErrors | null {
  const next = group.get('newPassword')?.value;
  const confirm = group.get('confirmPassword')?.value;
  if (!next || !confirm) return null;
  return next === confirm ? null : { passwordMismatch: true };
}

/**
 * Personal account settings page for profile details, avatar photo, email address, and password.
 */
@Component({
  selector: 'app-account',
  imports: [ReactiveFormsModule, RouterLink, UserAvatarComponent, TranslatePipe, LanguageSwitcherComponent],
  templateUrl: './account.html',
  styleUrl: './account.css',
})
export class AccountComponent implements OnInit {
  readonly authService = inject(AuthService);
  readonly i18n = inject(I18nService);
  readonly supportedLanguages = SUPPORTED_LANGUAGES;
  private readonly accountService = inject(AccountService);
  private readonly avatarService = inject(UserAvatarService);
  private readonly weddingContext = inject(WeddingContextService);
  private readonly location = inject(Location);
  private readonly router = inject(Router);
  private readonly changeDetector = inject(ChangeDetectorRef);

  readonly isUploadingAvatar = signal(false);
  readonly avatarMessage = signal('');
  readonly avatarError = signal('');

  readonly isSavingProfile = signal(false);
  readonly profileMessage = signal('');
  readonly profileError = signal('');

  readonly isSavingEmail = signal(false);
  readonly emailMessage = signal('');
  readonly emailError = signal('');

  readonly isSavingPassword = signal(false);
  readonly passwordMessage = signal('');
  readonly passwordError = signal('');

  readonly languageMessage = signal('');
  readonly languageError = signal('');

  readonly profileForm = new FormGroup({
    name: new FormControl('', {
      nonNullable: true,
      validators: [Validators.required, Validators.maxLength(120)],
    }),
    bio: new FormControl('', {
      nonNullable: true,
      validators: [Validators.maxLength(300)],
    }),
  });

  readonly emailForm = new FormGroup({
    newEmail: new FormControl('', {
      nonNullable: true,
      validators: [Validators.required, Validators.email],
    }),
    currentPassword: new FormControl('', {
      nonNullable: true,
      validators: [Validators.required],
    }),
  });

  readonly passwordForm = new FormGroup(
    {
      currentPassword: new FormControl('', {
        nonNullable: true,
        validators: [Validators.required],
      }),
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

  ngOnInit(): void {
    const cached = this.authService.currentUser();
    if (cached) {
      this.patchProfileAndEmail(cached.name, cached.bio ?? '', cached.email);
    }

    this.authService.refreshMe().subscribe({
      next: (user) => {
        this.patchProfileAndEmail(user.name, user.bio ?? '', user.email);
        this.changeDetector.markForCheck();
      },
      error: () => {
        // Keep cached user if refresh fails transiently.
      },
    });
  }

  get bioLength(): number {
    return this.profileForm.controls.bio.value.length;
  }

  /** Navigates back to the prior page, or falls back to the weddings hub. */
  goBack(): void {
    if (window.history.length > 1) {
      this.location.back();
      return;
    }
    void this.router.navigate(['/weddings']);
  }

  /** Signs out and clears cached wedding and avatar blob state. */
  signOut(): void {
    this.weddingContext.clear();
    this.avatarService.clearAll();
    this.authService.logout(true);
  }

  /** Uploads a new avatar image after client-side type and size validation. */
  onAvatarSelected(event: Event, input: HTMLInputElement): void {
    const file = (event.target as HTMLInputElement).files?.[0] ?? null;
    if (!file) return;

    this.avatarMessage.set('');
    this.avatarError.set('');

    if (!ALLOWED_AVATAR_TYPES.has(file.type)) {
      this.avatarError.set(this.i18n.t('account.avatarTypeError'));
      input.value = '';
      return;
    }

    if (file.size > MAX_AVATAR_BYTES) {
      this.avatarError.set(this.i18n.t('account.avatarSizeError'));
      input.value = '';
      return;
    }

    this.isUploadingAvatar.set(true);
    this.accountService.uploadAvatar(file).subscribe({
      next: () => {
        this.isUploadingAvatar.set(false);
        this.avatarMessage.set(this.i18n.t('account.avatarSaved'));
        input.value = '';
        this.changeDetector.markForCheck();
      },
      error: (err: unknown) => {
        this.isUploadingAvatar.set(false);
        this.avatarError.set(
          extractLocalizedApiErrorMessage(err, this.i18n, 'account.avatarUploadError'),
        );
        input.value = '';
        this.changeDetector.markForCheck();
      },
    });
  }

  /** Removes the current user's profile photo. */
  removeAvatar(): void {
    this.avatarMessage.set('');
    this.avatarError.set('');
    this.isUploadingAvatar.set(true);

    this.accountService.deleteAvatar().subscribe({
      next: () => {
        this.isUploadingAvatar.set(false);
        this.avatarMessage.set(this.i18n.t('account.avatarRemoved'));
        this.changeDetector.markForCheck();
      },
      error: (err: unknown) => {
        this.isUploadingAvatar.set(false);
        this.avatarError.set(
          extractLocalizedApiErrorMessage(err, this.i18n, 'account.avatarRemoveError'),
        );
        this.changeDetector.markForCheck();
      },
    });
  }

  /** Persists the user's selected display/email language to PostgreSQL. */
  async onLanguageSelected(event: Event): Promise<void> {
    const select = event.target as HTMLSelectElement;
    const lang = select.value as AppLanguage;
    if (!lang || lang === this.i18n.language()) {
      return;
    }

    this.languageMessage.set('');
    this.languageError.set('');
    const ok = await this.i18n.setLanguage(lang, { persistToAccount: true });
    if (ok) {
      this.languageMessage.set(this.i18n.t('account.languageSaved'));
    } else {
      this.languageError.set(this.i18n.t('account.languageError'));
    }
    this.changeDetector.markForCheck();
  }

  /** Saves updated full name and short bio. */
  saveProfile(): void {
    if (this.profileForm.invalid) {
      this.profileForm.markAllAsTouched();
      return;
    }

    const raw = this.profileForm.getRawValue();
    const trimmedName = raw.name.trim();
    if (!trimmedName) {
      this.profileForm.controls.name.setErrors({ required: true });
      this.profileForm.controls.name.markAsTouched();
      return;
    }

    this.isSavingProfile.set(true);
    this.profileMessage.set('');
    this.profileError.set('');

    this.accountService
      .updateProfile({
        name: trimmedName,
        bio: raw.bio.trim() || null,
      })
      .subscribe({
        next: (user) => {
          this.isSavingProfile.set(false);
          this.profileForm.patchValue({ name: user.name, bio: user.bio ?? '' });
          this.profileMessage.set(this.i18n.t('account.profileSaved'));
          this.changeDetector.markForCheck();
        },
        error: (err: unknown) => {
          this.isSavingProfile.set(false);
          this.profileError.set(
            extractLocalizedApiErrorMessage(err, this.i18n, 'account.profileError'),
          );
          this.changeDetector.markForCheck();
        },
      });
  }

  /** Updates the user's email address after confirming their current password. */
  saveEmail(): void {
    if (this.emailForm.invalid) {
      this.emailForm.markAllAsTouched();
      return;
    }

    const raw = this.emailForm.getRawValue();
    this.isSavingEmail.set(true);
    this.emailMessage.set('');
    this.emailError.set('');

    this.accountService
      .updateEmail({
        newEmail: raw.newEmail.trim(),
        currentPassword: raw.currentPassword,
      })
      .subscribe({
        next: (session) => {
          this.isSavingEmail.set(false);
          this.emailForm.reset({ newEmail: session.user.email, currentPassword: '' });
          this.emailMessage.set(this.i18n.t('account.emailSaved'));
          this.changeDetector.markForCheck();
        },
        error: (err: unknown) => {
          this.isSavingEmail.set(false);
          this.emailError.set(
            extractLocalizedApiErrorMessage(err, this.i18n, 'account.emailUpdateError'),
          );
          this.changeDetector.markForCheck();
        },
      });
  }

  /** Changes the signed-in user's password. */
  changePassword(): void {
    if (this.passwordForm.invalid) {
      this.passwordForm.markAllAsTouched();
      return;
    }

    const raw = this.passwordForm.getRawValue();
    this.isSavingPassword.set(true);
    this.passwordMessage.set('');
    this.passwordError.set('');

    this.accountService
      .changePassword({
        currentPassword: raw.currentPassword,
        newPassword: raw.newPassword,
      })
      .subscribe({
        next: () => {
          this.isSavingPassword.set(false);
          this.passwordForm.reset({ currentPassword: '', newPassword: '', confirmPassword: '' });
          this.passwordMessage.set(this.i18n.t('account.passwordSaved'));
          this.changeDetector.markForCheck();
        },
        error: (err: unknown) => {
          this.isSavingPassword.set(false);
          this.passwordError.set(
            extractLocalizedApiErrorMessage(err, this.i18n, 'account.passwordUpdateError'),
          );
          this.changeDetector.markForCheck();
        },
      });
  }

  private patchProfileAndEmail(name: string, bio: string, email: string): void {
    this.profileForm.patchValue({ name, bio });
    if (!this.emailForm.dirty) {
      this.emailForm.controls.newEmail.setValue(email);
    }
  }
}
