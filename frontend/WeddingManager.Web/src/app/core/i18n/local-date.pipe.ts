import { formatDate } from '@angular/common';
import { Pipe, PipeTransform, inject } from '@angular/core';
import { I18nService } from './i18n.service';
import { AppLanguage } from './i18n.types';

/**
 * Locale-aware date pipe wrapping Angular's `formatDate` with the active `I18nService` language.
 */
@Pipe({
  name: 'lDate',
  standalone: true,
  pure: false,
})
export class LocalDatePipe implements PipeTransform {
  private readonly i18n = inject(I18nService);

  private lastLang?: AppLanguage;
  private lastValue?: string | number | Date | null;
  private lastFormat?: string;
  private lastTimezone?: string;
  private lastResult = '';

  transform(
    value: string | number | Date | null | undefined,
    format = 'mediumDate',
    timezone?: string,
  ): string {
    if (value === null || value === undefined || value === '') {
      return '';
    }

    const lang = this.i18n.language();
    if (
      lang === this.lastLang &&
      value === this.lastValue &&
      format === this.lastFormat &&
      timezone === this.lastTimezone
    ) {
      return this.lastResult;
    }

    this.lastLang = lang;
    this.lastValue = value;
    this.lastFormat = format;
    this.lastTimezone = timezone;

    try {
      this.lastResult = formatDate(value, format, lang, timezone);
    } catch {
      this.lastResult = '';
    }
    return this.lastResult;
  }
}
