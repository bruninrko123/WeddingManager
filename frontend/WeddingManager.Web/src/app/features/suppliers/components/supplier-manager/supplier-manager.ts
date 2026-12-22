import {
  ChangeDetectorRef,
  Component,
  DestroyRef,
  ElementRef,
  HostListener,
  computed,
  effect,
  inject,
  signal,
  viewChild,
} from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { FormsModule } from '@angular/forms';
import { ActivatedRoute, Router, RouterLink } from '@angular/router';
import { WeddingPermissionService } from '../../../../core/auth/wedding-permission.service';
import {
  getSupplierCategoryLabel as resolveSupplierCategoryLabel,
  getSupplierStatusLabel as resolveSupplierStatusLabel,
} from '../../../../core/i18n/enum-labels';
import { I18nService } from '../../../../core/i18n/i18n.service';
import { TranslatePipe } from '../../../../core/i18n/translate.pipe';
import { WeddingContextService } from '../../../wedding/services/wedding-context.service';
import {
  Supplier,
  SupplierCategory,
  SupplierStatus,
} from '../../models/supplier';
import { SupplierService } from '../../services/supplier';
import { SupplierFormComponent } from '../supplier-form/supplier-form';

/**
 * Clean divider-separated Suppliers directory with a calm 3-control toolbar,
 * Filters popover (status & category), removable active chips, and read-only Archived view.
 */
@Component({
  selector: 'app-supplier-manager',
  imports: [FormsModule, RouterLink, SupplierFormComponent, TranslatePipe],
  templateUrl: './supplier-manager.html',
  styleUrl: './supplier-manager.css',
})
export class SupplierManagerComponent {
  readonly weddingContext = inject(WeddingContextService);
  private readonly i18n = inject(I18nService);
  private readonly supplierService = inject(SupplierService);
  private readonly permissionService = inject(WeddingPermissionService);
  private readonly route = inject(ActivatedRoute);
  private readonly router = inject(Router);
  private readonly destroyRef = inject(DestroyRef);
  private readonly changeDetector = inject(ChangeDetectorRef);

  readonly filterPopoverContainer = viewChild<ElementRef<HTMLElement>>('filterPopoverContainer');

  readonly suppliers = signal<Supplier[]>([]);
  readonly isFormOpen = signal(false);
  readonly isFilterPopoverOpen = signal(false);
  readonly showArchived = signal(false);
  readonly statusFilter = signal<'all' | SupplierStatus>('all');
  readonly categoryFilter = signal<'all' | SupplierCategory>('all');
  readonly searchQuery = signal('');
  readonly isLoading = signal(false);
  readonly errorMessage = signal('');

  readonly activeFilterCount = computed(
    () => (this.statusFilter() !== 'all' ? 1 : 0) + (this.categoryFilter() !== 'all' ? 1 : 0),
  );

  readonly SupplierStatus = SupplierStatus;
  readonly SupplierCategory = SupplierCategory;

  readonly statusValues: readonly ('all' | SupplierStatus)[] = [
    'all',
    SupplierStatus.Researching,
    SupplierStatus.Quoted,
    SupplierStatus.Booked,
  ];

  readonly categoryValues: readonly ('all' | SupplierCategory)[] = [
    'all',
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
      return;
    }
    if (this.isFilterPopoverOpen()) {
      this.closeFilterPopover();
    }
  }

  @HostListener('document:click', ['$event'])
  onDocumentClick(event: MouseEvent): void {
    if (!this.isFilterPopoverOpen()) return;
    const container = this.filterPopoverContainer()?.nativeElement;
    const target = event.target as Node | null;
    if (!container || !target || !container.contains(target)) {
      this.closeFilterPopover();
    }
  }

  /** Switches between Active and Archived supplier views and syncs the URL query param. */
  toggleArchived(archived: boolean): void {
    if (this.showArchived() === archived) return;
    this.showArchived.set(archived);
    this.isFormOpen.set(false);
    this.isFilterPopoverOpen.set(false);
    void this.router.navigate([], {
      relativeTo: this.route,
      queryParams: archived ? { view: 'archived' } : { view: null },
      queryParamsHandling: 'merge',
      replaceUrl: true,
    });
  }

  toggleFilterPopover(): void {
    this.isFilterPopoverOpen.update((open) => !open);
  }

  closeFilterPopover(): void {
    this.isFilterPopoverOpen.set(false);
  }

  clearStatusFilter(): void {
    this.statusFilter.set('all');
  }

  clearCategoryFilter(): void {
    this.categoryFilter.set('all');
  }

  clearFilters(): void {
    this.statusFilter.set('all');
    this.categoryFilter.set('all');
  }

  onCategoryFilterChange(value: string): void {
    this.categoryFilter.set(value === 'all' ? 'all' : (Number(value) as SupplierCategory));
  }

  openCreateForm(): void {
    this.isFilterPopoverOpen.set(false);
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
    return resolveSupplierStatusLabel(this.i18n, status);
  }

  getStatusFilterLabel(value: 'all' | SupplierStatus): string {
    return value === 'all' ? this.i18n.t('suppliers.allStatus') : this.getStatusLabel(value);
  }

  getStatusClass(status: SupplierStatus): string {
    if (status === SupplierStatus.Booked) return 'badge-booked';
    if (status === SupplierStatus.Quoted) return 'badge-quoted';
    return 'badge-researching';
  }

  getCategoryLabel(category: SupplierCategory | null | undefined): string {
    return resolveSupplierCategoryLabel(this.i18n, category ?? SupplierCategory.Other);
  }

  getCategoryFilterLabel(value: 'all' | SupplierCategory): string {
    return value === 'all' ? this.i18n.t('common.allCategories') : this.getCategoryLabel(value);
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
        this.errorMessage.set(this.i18n.t('suppliers.loadError'));
        this.changeDetector.markForCheck();
      },
    });
  }
}
