import { Component, effect, inject } from '@angular/core';
import { RouterOutlet } from '@angular/router';
import { AuthService } from './core/auth/auth.service';
import { ErrorToastComponent } from './core/errors/error-toast.component';
import { I18nService } from './core/i18n/i18n.service';

@Component({
  selector: 'app-root',
  imports: [RouterOutlet, ErrorToastComponent],
  templateUrl: './app.html',
  styleUrl: './app.css',
})
export class App {
  private readonly i18n = inject(I18nService);
  private readonly authService = inject(AuthService);

  constructor() {
    this.i18n.init();

    // Keep the active UI language synchronized with the authenticated user's persisted DB preference.
    effect(() => {
      const preferredLanguage = this.authService.currentUser()?.preferredLanguage;
      if (preferredLanguage) {
        this.i18n.applyLanguageFromUser(preferredLanguage);
      }
    });

    // Pick up cross-device language preference changes on app reload.
    if (this.authService.isAuthenticated()) {
      this.authService.refreshMe().subscribe({ error: () => {} });
    }
  }
}
