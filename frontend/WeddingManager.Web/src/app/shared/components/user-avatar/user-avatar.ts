import { ChangeDetectorRef, Component, effect, inject, input, signal } from '@angular/core';
import { UserAvatarService } from '../../../core/account/user-avatar.service';
import { TranslatePipe } from '../../../core/i18n/translate.pipe';

/**
 * Displays a user's authenticated profile photo with a warm initials fallback.
 */
@Component({
  selector: 'app-user-avatar',
  imports: [TranslatePipe],
  templateUrl: './user-avatar.html',
  styleUrl: './user-avatar.css',
})
export class UserAvatarComponent {
  private readonly avatarService = inject(UserAvatarService);
  private readonly changeDetector = inject(ChangeDetectorRef);

  readonly userId = input.required<string>();
  readonly name = input<string>('');
  readonly hasProfileImage = input<boolean>(false);
  readonly size = input<'sm' | 'md' | 'lg'>('md');

  readonly imageUrl = signal<string | null>(null);

  constructor() {
    effect((onCleanup) => {
      const uid = this.userId();
      const hasImage = this.hasProfileImage();
      this.avatarService.version();

      if (!uid || !hasImage) {
        this.imageUrl.set(null);
        return;
      }

      const sub = this.avatarService.getAvatarUrl(uid).subscribe((url) => {
        this.imageUrl.set(url);
        this.changeDetector.markForCheck();
      });
      onCleanup(() => sub.unsubscribe());
    });
  }

  get initials(): string {
    return this.avatarService.getInitials(this.name());
  }
}
