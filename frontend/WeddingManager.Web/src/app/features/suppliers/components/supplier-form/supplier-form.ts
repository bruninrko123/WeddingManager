import { ChangeDetectorRef, Component, EventEmitter, Input, OnChanges, Output, inject } from '@angular/core';
import { FormControl, FormGroup, ReactiveFormsModule, Validators } from '@angular/forms';
import {
  SUPPLIER_CATEGORY_LABELS,
  SUPPLIER_STATUS_LABELS,
  Supplier,
  SupplierCategory,
  SupplierStatus,
} from '../../models/supplier';
import { SupplierService } from '../../services/supplier';

/** Form component for creating a new supplier or editing an active supplier's details. */
@Component({
  selector: 'app-supplier-form',
  imports: [ReactiveFormsModule],
  templateUrl: './supplier-form.html',
  styleUrl: './supplier-form.css',
})
export class SupplierFormComponent implements OnChanges {
  private readonly supplierService = inject(SupplierService);
  private readonly changeDetector = inject(ChangeDetectorRef);

  @Input({ required: true }) weddingId!: string;
  @Input() supplier: Supplier | null = null;
  @Output() saved = new EventEmitter<Supplier>();
  @Output() cancelled = new EventEmitter<void>();

  readonly statuses: { value: SupplierStatus; label: string }[] = [
    { value: SupplierStatus.Researching, label: SUPPLIER_STATUS_LABELS[SupplierStatus.Researching] },
    { value: SupplierStatus.Quoted, label: SUPPLIER_STATUS_LABELS[SupplierStatus.Quoted] },
    { value: SupplierStatus.Booked, label: SUPPLIER_STATUS_LABELS[SupplierStatus.Booked] },
  ];

  readonly categories: { value: SupplierCategory; label: string }[] = [
    { value: SupplierCategory.Venue, label: SUPPLIER_CATEGORY_LABELS[SupplierCategory.Venue] },
    { value: SupplierCategory.Catering, label: SUPPLIER_CATEGORY_LABELS[SupplierCategory.Catering] },
    { value: SupplierCategory.Photography, label: SUPPLIER_CATEGORY_LABELS[SupplierCategory.Photography] },
    { value: SupplierCategory.FloralsAndDecor, label: SUPPLIER_CATEGORY_LABELS[SupplierCategory.FloralsAndDecor] },
    { value: SupplierCategory.MusicAndDj, label: SUPPLIER_CATEGORY_LABELS[SupplierCategory.MusicAndDj] },
    { value: SupplierCategory.AttireAndBeauty, label: SUPPLIER_CATEGORY_LABELS[SupplierCategory.AttireAndBeauty] },
    { value: SupplierCategory.Planning, label: SUPPLIER_CATEGORY_LABELS[SupplierCategory.Planning] },
    { value: SupplierCategory.Transport, label: SUPPLIER_CATEGORY_LABELS[SupplierCategory.Transport] },
    { value: SupplierCategory.Other, label: SUPPLIER_CATEGORY_LABELS[SupplierCategory.Other] },
  ];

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
        this.errorMessage = 'Could not save supplier details. Please try again.';
        this.changeDetector.markForCheck();
      },
    });
  }
}
