import { Component, EventEmitter, Input, OnChanges, Output, inject, signal } from '@angular/core';
import { FormControl, FormGroup, ReactiveFormsModule, Validators } from '@angular/forms';
import { map } from 'rxjs';
import { I18nService } from '../../../../core/i18n/i18n.service';
import {
  AppLanguage,
  SUPPORTED_LANGUAGES,
  normalizeLanguage,
} from '../../../../core/i18n/i18n.types';
import { TranslatePipe } from '../../../../core/i18n/translate.pipe';
import { Wedding } from '../../../wedding/models/wedding';
import { WeddingService } from '../../../wedding/services/wedding';

/** Reusable reactive form for creating a wedding or editing an existing wedding's details. */
@Component({
  selector: 'app-wedding-form',
  imports: [ReactiveFormsModule, TranslatePipe],
  templateUrl: './wedding-form.html',
  styleUrl: './wedding-form.css',
})
export class WeddingForm implements OnChanges {
  private readonly weddingService = inject(WeddingService);
  private readonly i18n = inject(I18nService);

  readonly languages = SUPPORTED_LANGUAGES;

  weddingForm = new FormGroup({
    name: new FormControl('', { nonNullable: true, validators: [Validators.required] }),
    weddingDate: new FormControl('', { nonNullable: true, validators: [Validators.required] }),
    location: new FormControl('', { nonNullable: true, validators: [Validators.required] }),
    defaultLanguage: new FormControl<AppLanguage>(this.i18n.language(), {
      nonNullable: true,
      validators: [Validators.required],
    }),
  });

  @Input() wedding: Wedding | null = null;
  @Output() saved = new EventEmitter<string>();
  @Output() cancelled = new EventEmitter<void>();

  readonly isSaving = signal(false);
  readonly errorMessage = signal('');

  ngOnChanges(): void {
    this.errorMessage.set('');
    this.weddingForm.reset({
      name: this.wedding?.name ?? '',
      weddingDate: this.wedding?.weddingDate ?? '',
      location: this.wedding?.location ?? '',
      defaultLanguage: normalizeLanguage(this.wedding?.defaultLanguage) ?? this.i18n.language(),
    });
  }

  /** Saves either a new wedding or updates the provided `wedding`, emitting its ID on success. */
  onSubmit(): void {
    if (this.weddingForm.invalid || !this.weddingForm.controls.weddingDate.value) {
      this.weddingForm.markAllAsTouched();
      return;
    }

    const weddingData = this.weddingForm.getRawValue();
    const request = this.wedding
      ? this.weddingService.updateWedding(this.wedding.id, weddingData).pipe(map(() => this.wedding!.id))
      : this.weddingService.createWedding(weddingData).pipe(map((result) => result.id));

    this.isSaving.set(true);
    this.errorMessage.set('');
    request.subscribe({
      next: (weddingId) => {
        this.isSaving.set(false);
        this.saved.emit(weddingId);
      },
      error: () => {
        this.isSaving.set(false);
        this.errorMessage.set(this.i18n.t('weddingForm.saveError'));
      },
    });
  }
}
