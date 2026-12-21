import { ChangeDetectorRef, Component, inject, signal } from '@angular/core';
import { ActivatedRoute, RouterLink } from '@angular/router';
import { AuthService } from '../../../core/auth/auth.service';
import { extractApiError } from '../../../core/errors/api-error';
import { WeddingJoinLinkService } from '../../wedding/services/wedding-join-link';

type JoinPageState =
  | 'loading'
  | 'inactive'
  | 'ready'
  | 'submitted'
  | 'already-pending'
  | 'already-member';

/**
 * Mixed-state shareable invite link route (`/join?code=...`) guiding guests through auth
 * and submitting an owner-approved join request for authenticated users.
 */
@Component({
  selector: 'app-join-link',
  imports: [RouterLink],
  templateUrl: './join-link.html',
  styleUrl: './join-link.css',
})
export class JoinLinkComponent {
  readonly authService = inject(AuthService);
  private readonly joinLinkService = inject(WeddingJoinLinkService);
  private readonly route = inject(ActivatedRoute);
  private readonly changeDetector = inject(ChangeDetectorRef);

  readonly code = this.route.snapshot.queryParamMap.get('code')?.trim() ?? '';
  private readonly autoSubmit = this.route.snapshot.queryParamMap.get('submit') === '1';

  readonly pageState = signal<JoinPageState>('loading');
  readonly weddingName = signal('');
  readonly isSubmitting = signal(false);
  readonly errorMessage = signal('');

  constructor() {
    if (!this.code) {
      this.pageState.set('inactive');
      this.errorMessage.set('This invite link is missing a code.');
      return;
    }

    this.joinLinkService.previewShareLink(this.code).subscribe({
      next: (preview) => {
        if (!preview.isActive) {
          this.pageState.set('inactive');
          this.errorMessage.set('This invite link is invalid or has been disabled by the owner.');
          this.changeDetector.markForCheck();
          return;
        }

        this.weddingName.set(preview.weddingName);
        this.pageState.set('ready');
        this.changeDetector.markForCheck();

        if (this.autoSubmit && this.authService.isAuthenticated()) {
          this.requestToJoin();
        }
      },
      error: (err: unknown) => {
        this.pageState.set('inactive');
        this.errorMessage.set(
          extractApiError(err, 'This invite link could not be verified right now.').message,
        );
        this.changeDetector.markForCheck();
      },
    });
  }

  requestToJoin(): void {
    if (!this.code || this.isSubmitting()) return;

    this.isSubmitting.set(true);
    this.errorMessage.set('');

    this.joinLinkService.submitJoinRequest(this.code).subscribe({
      next: (res) => {
        this.isSubmitting.set(false);
        this.weddingName.set(res.weddingName || this.weddingName());
        this.pageState.set('submitted');
        this.changeDetector.markForCheck();
      },
      error: (err: unknown) => {
        this.isSubmitting.set(false);
        const parsed = extractApiError(err, 'We could not submit your request right now.');
        if (parsed.errorCode === 'already_member') {
          this.pageState.set('already-member');
        } else if (parsed.errorCode === 'request_already_pending') {
          this.pageState.set('already-pending');
        } else if (parsed.errorCode === 'share_link_inactive' || parsed.status === 404) {
          this.pageState.set('inactive');
          this.errorMessage.set(parsed.message);
        } else {
          this.errorMessage.set(parsed.message);
        }
        this.changeDetector.markForCheck();
      },
    });
  }

  switchAccount(): void {
    this.errorMessage.set('');
    this.authService.logout(false);
    this.changeDetector.markForCheck();
  }
}
