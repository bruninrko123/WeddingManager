import { Pipe, PipeTransform, inject } from '@angular/core';
import { I18nService } from './i18n.service';
import { AppLanguage, TranslationDictionary, TranslationKey, TranslationParams } from './i18n.types';

/**
 * Runtime translation pipe that updates instantaneously when the active language changes.
 */
@Pipe({
  name: 't',
  standalone: true,
  pure: false,
})
export class TranslatePipe implements PipeTransform {
  private readonly i18n = inject(I18nService);

  private lastLang?: AppLanguage;
  private lastDict?: TranslationDictionary;
  private lastKey?: TranslationKey;
  private lastParamsSignature?: string;
  private lastResult = '';

  transform(key: TranslationKey, params?: TranslationParams): string {
    const lang = this.i18n.language();
    const dict = this.i18n.activeDictionary();
    const paramsSignature = params ? JSON.stringify(params) : '';

    if (
      lang === this.lastLang &&
      dict === this.lastDict &&
      key === this.lastKey &&
      paramsSignature === this.lastParamsSignature
    ) {
      return this.lastResult;
    }

    this.lastLang = lang;
    this.lastDict = dict;
    this.lastKey = key;
    this.lastParamsSignature = paramsSignature;
    this.lastResult = this.i18n.t(key, params);
    return this.lastResult;
  }
}
