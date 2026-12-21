import { ChangeDetectionStrategy, Component, inject } from '@angular/core';
import { TranslatePipe } from '../i18n/translate.pipe';
import { ErrorNotificationService } from './error-notification.service';

@Component({
  selector: 'app-error-toast',
  standalone: true,
  imports: [TranslatePipe],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    @if (notifications().length > 0) {
      <div class="toast-stack" role="region" [attr.aria-label]="'common.errorNotifications' | t">
        @for (toast of notifications(); track toast.id) {
          <div class="toast-card" role="alert" aria-live="assertive">
            <div class="toast-accent" aria-hidden="true"></div>
            <div class="toast-body">
              <p class="toast-message">{{ toast.message }}</p>
              @if (toast.errorId && !toast.message.includes(toast.errorId)) {
                <p class="toast-ref">{{ 'errors.reference' | t: { errorId: toast.errorId } }}</p>
              }
            </div>
            <button
              type="button"
              class="toast-close"
              (click)="dismiss(toast.id)"
              [attr.aria-label]="'common.dismissError' | t"
            >
              &times;
            </button>
          </div>
        }
      </div>
    }
  `,
  styles: `
    .toast-stack {
      position: fixed;
      right: 1.25rem;
      bottom: 1.25rem;
      z-index: 1200;
      display: flex;
      flex-direction: column;
      gap: 0.75rem;
      max-width: min(26rem, calc(100vw - 2rem));
      pointer-events: none;
    }

    .toast-card {
      pointer-events: auto;
      display: flex;
      align-items: flex-start;
      gap: 0.75rem;
      background: var(--surface, #ffffff);
      color: var(--ink, #34332f);
      border: 1px solid var(--danger-border, #e8c5c0);
      border-radius: 10px;
      box-shadow: 0 10px 28px rgba(52, 51, 47, 0.14);
      padding: 0.875rem 1rem;
      overflow: hidden;
      position: relative;
    }

    .toast-accent {
      position: absolute;
      left: 0;
      top: 0;
      bottom: 0;
      width: 4px;
      background: var(--danger, #b5534a);
    }

    .toast-body {
      flex: 1;
      min-width: 0;
      padding-left: 0.25rem;
    }

    .toast-message {
      margin: 0;
      font-size: 0.875rem;
      line-height: 1.45;
      color: var(--ink, #34332f);
      overflow-wrap: anywhere;
    }

    .toast-ref {
      margin: 0.25rem 0 0;
      font-size: 0.75rem;
      color: var(--muted, #767067);
      font-family: ui-monospace, SFMono-Regular, Menlo, Monaco, Consolas, monospace;
      overflow-wrap: anywhere;
    }

    .toast-close {
      background: transparent;
      border: none;
      color: var(--muted, #767067);
      cursor: pointer;
      font-size: 1.15rem;
      line-height: 1;
      padding: 0.125rem 0.25rem;
      border-radius: 4px;
    }

    .toast-close:hover {
      color: var(--ink, #34332f);
      background: rgba(52, 51, 47, 0.06);
    }
  `,
})
export class ErrorToastComponent {
  private readonly notificationService = inject(ErrorNotificationService);
  protected readonly notifications = this.notificationService.notifications;

  protected dismiss(id: number): void {
    this.notificationService.dismiss(id);
  }
}
