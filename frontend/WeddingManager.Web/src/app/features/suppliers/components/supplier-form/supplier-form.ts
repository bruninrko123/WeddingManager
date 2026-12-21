import { ChangeDetectorRef, Component, EventEmitter, Input, OnChanges, Output, inject } from '@angular/core';
import { FormControl, FormGroup, ReactiveFormsModule, Validators } from '@angular/forms';
import {
  getSupplierCategoryLabel,
  getSupplierStatusLabel,
} from '../../../../core/i18n/enum-labels';
import { I18nService } from '../../../../core/i18n/i18n.service';
import { TranslatePipe } from '../../../../core/i18n/translate.pipe';
import { Supplier, SupplierCategory, SupplierStatus } from '../../models/supplier';
import { SupplierService } from '../../services/supplier';

/** Form component for creating a new supplier or editing an active supplier's details. */
@Component({
  selector: 'app-supplier-form',
  imports: [ReactiveFormsModule, TranslatePipe],
  templateUrl: './supplier-form.html',
  styleUrl: './supplier-form.css',
})
export class SupplierFormComponent implements OnChanges {
  private readonly supplierService = inject(SupplierService);
  private readonly i18n = inject(I18nService);
  private readonly changeDetector = inject(ChangeDetectorRef);

  @Input({ required: true }) weddingId!: string;
  @Input() supplier: Supplier | null = null;
  @Output() saved = new EventEmitter<Supplier>();
  @Output() cancelled = new EventEmitter<void>();

  readonly statusValues: readonly SupplierStatus[] = [
    SupplierStatus.Researching,
    SupplierStatus.Quoted,
    SupplierStatus.Booked,
  ];

  readonly categoryValues: readonly SupplierCategory[] = [
    SupplierCategory.Venue,
    SupplierCategory.Catering,
    SupplierCategory.Photography,
    SupplierCategory.FloralsAndDecor,
    SupplierCategory.MusicAndDj,
    SupplierCategory.AttireAndBeauty,
    SupplierCategory.Planning,
    SupplierCategory.Transport,
    SupplierCategory.Other,
  ];

  getStatusLabel(status: SupplierStatus): string {
    return getSupplierStatusLabel(this.i18n, status);
  }

  getCategoryLabel(category: SupplierCategory): string {
    return getSupplierCategoryLabel(this.i18n, category);
  }

  readonly supplierForm = new FormGroup({
    name: new FormControl('', { nonNullable: true, validators: [Validators.required] }),
    category: new FormControl<SupplierCategory>(SupplierCategory.Other, { nonNullable: true }),
    status: new FormControl<SupplierStatus>(SupplierStatus.Researching, { nonNullable: true }),
    email: new FormControl('', { nonNullable: true }),
    phoneNumber: new FormControl('', { nonNullable: true }),
    description: new FormControl('', { nonNullable: true }),
  });

  isSaving = false;
  errorMessage = '';

  ngOnChanges(): void {
    this.errorMessage = '';
    this.supplierForm.reset({
      name: this.supplier?.name ?? '',
      category: this.supplier?.category ?? SupplierCategory.Other,
      status: this.supplier?.status ?? SupplierStatus.Researching,
      email: this.supplier?.email ?? '',
      phoneNumber: this.supplier?.phoneNumber ?? '',
      description: this.supplier?.description ?? '',
    });
  }

  /** Validates and submits supplier details, trimming fields and emitting the saved supplier. */
  onSubmit(): void {
    if (this.isSaving) return;
    if (this.supplierForm.invalid) {
      this.supplierForm.markAllAsTouched();
      return;
    }

    const raw = this.supplierForm.getRawValue();
    const payload = {
      name: raw.name.trim(),
      email: raw.email.trim(),
      phoneNumber: raw.phoneNumber.trim(),
      description: raw.description.trim(),
      status: Number(raw.status) as SupplierStatus,
      category: Number(raw.category) as SupplierCategory,
    };

    if (!payload.name) {
      this.supplierForm.controls.name.setErrors({ required: true });
      this.supplierForm.controls.name.markAsTouched();
      return;
    }

    this.isSaving = true;
    this.errorMessage = '';
    const request = this.supplier
      ? this.supplierService.updateSupplier(this.weddingId, this.supplier.id, payload)
      : this.supplierService.createSupplier(this.weddingId, payload);

    request.subscribe({
      next: (savedSupplier) => {
        this.isSaving = false;
        this.saved.emit(savedSupplier);
        this.changeDetector.markForCheck();
      },
      error: () => {
        this.isSaving = false;
        this.errorMessage = this.i18n.t('supplierForm.saveError');
        this.changeDetector.markForCheck();
      },
    });
  }
}
