import {
  ChangeDetectorRef,
  Component,
  DestroyRef,
  HostListener,
  computed,
  effect,
  inject,
  signal,
} from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { FormsModule } from '@angular/forms';
import { ActivatedRoute, Router, RouterLink } from '@angular/router';
import { WeddingPermissionService } from '../../../../core/auth/wedding-permission.service';
import { WeddingContextService } from '../../../wedding/services/wedding-context.service';
import {
  SUPPLIER_CATEGORY_LABELS,
  SUPPLIER_STATUS_LABELS,
  Supplier,
  SupplierCategory,
  SupplierStatus,
} from '../../models/supplier';
import { SupplierService } from '../../services/supplier';
import { SupplierFormComponent } from '../supplier-form/supplier-form';

/**
 * Clean divider-separated Suppliers directory with Active/Archived toggle,
 * pipeline status & category filters, search, and navigation to details.
 */
@Component({
  selector: 'app-supplier-manager',
  imports: [FormsModule, RouterLink, SupplierFormComponent],
  templateUrl: './supplier-manager.html',
  styleUrl: './supplier-manager.css',
})
export class SupplierManagerComponent {
  readonly weddingContext = inject(WeddingContextService);
  private readonly supplierService = inject(SupplierService);
  private readonly permissionService = inject(WeddingPermissionService);
  private readonly route = inject(ActivatedRoute);
  private readonly router = inject(Router);
  private readonly destroyRef = inject(DestroyRef);
  private readonly changeDetector = inject(ChangeDetectorRef);

  readonly suppliers = signal<Supplier[]>([]);
  readonly isFormOpen = signal(false);
  readonly showArchived = signal(false);
  readonly statusFilter = signal<'all' | SupplierStatus>('all');
  readonly categoryFilter = signal<'all' | SupplierCategory>('all');
  readonly searchQuery = signal('');
  readonly isLoading = signal(false);
  readonly errorMessage = signal('');

  readonly SupplierStatus = SupplierStatus;
  readonly SupplierCategory = SupplierCategory;

  readonly statusOptions: { value: 'all' | SupplierStatus; label: string }[] = [
    { value: 'all', label: 'All stages' },
    { value: SupplierStatus.Researching, label: SUPPLIER_STATUS_LABELS[SupplierStatus.Researching] },
    { value: SupplierStatus.Quoted, label: SUPPLIER_STATUS_LABELS[SupplierStatus.Quoted] },
    { value: SupplierStatus.Booked, label: SUPPLIER_STATUS_LABELS[SupplierStatus.Booked] },
  ];

  readonly categoryOptions: { value: 'all' | SupplierCategory; label: string }[] = [
    { value: 'all', label: 'All categories' },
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

  readonly canManageSuppliers = computed(() =>
    this.permissionService.hasPermission(this.weddingContext.currentUserRole(), 'ManageSuppliers'),
  );
  readonly canViewDocuments = computed(() =>
    this.permissionService.hasPermission(
      this.weddingContext.currentUserRole(),
      'ViewSupplierDocuments',
    ),
  );

  readonly filteredSuppliers = computed(() => {
    const query = this.searchQuery().trim().toLowerCase();
    const status = this.statusFilter();
    const category = this.categoryFilter();
    return this.suppliers().filter((supplier) => {
      if (status !== 'all' && supplier.status !== status) return false;
      if (category !== 'all' && (supplier.category ?? SupplierCategory.Other) !== category) {
        return false;
      }
      if (!query) return true;
      const categoryLabel = this.getCategoryLabel(supplier.category);
      const haystack = [
        supplier.name,
        categoryLabel,
        supplier.email,
        supplier.phoneNumber,
        supplier.description,
      ]
        .filter(Boolean)
        .join(' ')
        .toLowerCase();
      return haystack.includes(query);
    });
  });

  constructor() {
    this.route.queryParamMap.pipe(takeUntilDestroyed(this.destroyRef)).subscribe((params) => {
      const archived = params.get('view') === 'archived';
      this.showArchived.set(archived);
      if (params.get('compose') === '1' && !archived) {
        this.isFormOpen.set(true);
        void this.router.navigate([], {
          relativeTo: this.route,
          queryParams: { compose: null },
          queryParamsHandling: 'merge',
          replaceUrl: true,
        });
      }
    });

    effect(() => {
      const weddingId = this.weddingContext.activeWeddingId();
      const archived = this.showArchived();
      if (!weddingId) {
        this.suppliers.set([]);
        return;
      }
      this.loadSuppliers(weddingId, archived);
    });
  }

  @HostListener('document:keydown.escape')
  onEscapeKey(): void {
    if (this.isFormOpen()) {
      this.closeForm();
    }
  }

  /** Switches between Active and Archived supplier views and syncs the URL query param. */
  toggleArchived(archived: boolean): void {
    if (this.showArchived() === archived) return;
    this.showArchived.set(archived);
    this.isFormOpen.set(false);
    void this.router.navigate([], {
      relativeTo: this.route,
      queryParams: archived ? { view: 'archived' } : { view: null },
      queryParamsHandling: 'merge',
      replaceUrl: true,
    });
  }

  onCategoryFilterChange(value: string): void {
    this.categoryFilter.set(value === 'all' ? 'all' : (Number(value) as SupplierCategory));
  }

  openCreateForm(): void {
    this.isFormOpen.set(true);
  }

  closeForm(): void {
    this.isFormOpen.set(false);
  }

  /** Navigates directly to the newly created supplier's detail page. */
  onSupplierSaved(saved: Supplier): void {
    this.isFormOpen.set(false);
    const weddingId = this.weddingContext.activeWeddingId();
    if (weddingId) {
      void this.router.navigate(['/weddings', weddingId, 'suppliers', saved.id]);
    }
  }

  getStatusLabel(status: SupplierStatus): string {
    return SUPPLIER_STATUS_LABELS[status] ?? 'Researching';
  }

  getStatusClass(status: SupplierStatus): string {
    if (status === SupplierStatus.Booked) return 'badge-booked';
    if (status === SupplierStatus.Quoted) return 'badge-quoted';
    return 'badge-researching';
  }

  getCategoryLabel(category: SupplierCategory | null | undefined): string {
    return SUPPLIER_CATEGORY_LABELS[category ?? SupplierCategory.Other] ?? 'Other';
  }

  private loadSuppliers(weddingId: string, archived: boolean): void {
    this.isLoading.set(true);
    this.errorMessage.set('');
    const request = archived
      ? this.supplierService.getArchivedSuppliers(weddingId)
      : this.supplierService.getSuppliers(weddingId);

    request.subscribe({
      next: (items) => {
        this.suppliers.set(items);
        this.isLoading.set(false);
        this.changeDetector.markForCheck();
      },
      error: () => {
        this.isLoading.set(false);
        this.errorMessage.set('Could not load suppliers. Please try again.');
        this.changeDetector.markForCheck();
      },
    });
  }
}
