import { TestBed } from '@angular/core/testing';
import { beforeEach, describe, expect, it, vi } from 'vitest';
import { I18nService } from '../../../core/i18n/i18n.service';
import { LanguageSwitcherComponent } from './language-switcher';

describe('LanguageSwitcherComponent', () => {
  let i18n: I18nService;

  beforeEach(async () => {
    localStorage.clear();
    await TestBed.configureTestingModule({
      imports: [LanguageSwitcherComponent],
    }).compileComponents();
    i18n = TestBed.inject(I18nService);
  });

  it('renders all 3 supported languages and updates I18nService on change', () => {
    const setLangSpy = vi.spyOn(i18n, 'setLanguage').mockResolvedValue(true);

    const fixture = TestBed.createComponent(LanguageSwitcherComponent);
    fixture.detectChanges();

    const select = (fixture.nativeElement as HTMLElement).querySelector('select')!;
    const options = Array.from(select.querySelectorAll('option')).map((o) => o.value);
    expect(options).toEqual(['en', 'pt-BR', 'es']);

    select.value = 'pt-BR';
    select.dispatchEvent(new Event('change'));
    expect(setLangSpy).toHaveBeenCalledWith('pt-BR', { persistToAccount: true });
  });
});
