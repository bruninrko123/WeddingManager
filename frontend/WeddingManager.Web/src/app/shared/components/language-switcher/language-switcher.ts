import { ChangeDetectionStrategy, Component, inject, input } from '@angular/core';
import { I18nService } from '../../../core/i18n/i18n.service';
import { AppLanguage, SUPPORTED_LANGUAGES } from '../../../core/i18n/i18n.types';
import { TranslatePipe } from '../../../core/i18n/translate.pipe';

@Component({
  selector: 'app-language-switcher',
  standalone: true,
  imports: [TranslatePipe],
  templateUrl: './language-switcher.html',
  styleUrl: './language-switcher.css',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class LanguageSwitcherComponent {
  protected readonly i18n = inject(I18nService);
  protected readonly languages = SUPPORTED_LANGUAGES;

  readonly variant = input<'default' | 'sidebar' | 'subtle'>('default');
  readonly showLabel = input(false);
  readonly persistToAccount = input(true);

  protected onLanguageChange(event: Event): void {
    const select = event.target as HTMLSelectElement;
    const lang = select.value as AppLanguage;
    if (!lang || lang === this.i18n.language()) {
      return;
    }
    void this.i18n.setLanguage(lang, { persistToAccount: this.persistToAccount() });
  }
}
