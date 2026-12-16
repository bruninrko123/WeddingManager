import { ChangeDetectorRef, Component, computed, effect, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { WeddingPermissionService } from '../../../../core/auth/wedding-permission.service';
import { WeddingContextService } from '../../../wedding/services/wedding-context.service';
import { SUPPLIER_STATUS_LABELS, Supplier, SupplierStatus } from '../../models/supplier';
import { SupplierService } from '../../services/supplier';
import { SupplierDrawerComponent } from '../supplier-drawer/supplier-drawer';
import { SupplierFormComponent } from '../supplier-form/supplier-form';

/**
 * Suppliers directory with Active/Archived view toggle, pipeline status filters, search, and detail drawer.
 */
@Component({
  selector: 'app-supplier-manager',
  imports: [FormsModule, SupplierFormComponent, SupplierDrawerComponent],
  templateUrl: './supplier-manager.html',
  styleUrl: './supplier-manager.css',
})
export class SupplierManagerComponent {
  readonly weddingContext = inject(WeddingContextService);
  private readonly supplierService = inject(SupplierService);
  private readonly permissionService = inject(WeddingPermissionService);
  private readonly changeDetector = inject(ChangeDetectorRef);

  readonly suppliers = signal<Supplier[]>([]);
  readonly selectedSupplier = signal<Supplier | null>(null);
  readonly editingSupplier = signal<Supplier | null>(null);
  readonly isFormOpen = signal(false);
  readonly showArchived = signal(false);
  readonly statusFilter = signal<'all' | SupplierStatus>('all');
  readonly searchQuery = signal('');
  readonly isLoading = signal(false);
  readonly errorMessage = signal('');

  readonly SupplierStatus = SupplierStatus;

  readonly statusOptions: { value: 'all' | SupplierStatus; label: string }[] = [
    { value: 'all', label: 'All' },
    { value: SupplierStatus.Researching, label: SUPPLIER_STATUS_LABELS[SupplierStatus.Researching] },
    { value: SupplierStatus.Quoted, label: SUPPLIER_STATUS_LABELS[SupplierStatus.Quoted] },
    { value: SupplierStatus.Booked, label: SUPPLIER_STATUS_LABELS[SupplierStatus.Booked] },
  ];

  // Role-based UI gates; backend policies enforce the same permissions on API calls.
  readonly canManageSuppliers = computed(() =>
    this.permissionService.hasPermission(this.weddingContext.currentUserRole(), 'ManageSuppliers'),
  );
  readonly canViewDocuments = computed(() =>
    this.permissionService.hasPermission(
      this.weddingContext.currentUserRole(),
      'ViewSupplierDocuments',
    ),
  );
  readonly canManageDocuments = computed(() =>
    this.permissionService.hasPermission(
      this.weddingContext.currentUserRole(),
      'ManageSupplierDocuments',
    ),
  );

  readonly filteredSuppliers = computed(() => {
    const query = this.searchQuery().trim().toLowerCase();
    const status = this.statusFilter();
    return this.suppliers().filter((supplier) => {
      if (status !== 'all' && supplier.status !== status) return false;
      if (!query) return true;
      const haystack = [supplier.name, supplier.email, supplier.phoneNumber, supplier.description]
        .filter(Boolean)
        .join(' ')
        .toLowerCase();
      return haystack.includes(query);
    });
  });

  constructor() {
    // Reload the supplier list whenever the active wedding or Active/Archived tab changes.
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

  /** Switches between Active and Archived supplier views and clears open forms/drawers. */
  toggleArchived(archived: boolean): void {
    if (this.showArchived() === archived) return;
    this.showArchived.set(archived);
    this.selectedSupplier.set(null);
    this.isFormOpen.set(false);
  }

  openCreateForm(): void {
    this.editingSupplier.set(null);
    this.isFormOpen.set(true);
  }

  openEditForm(supplier: Supplier): void {
    this.selectedSupplier.set(null);
    this.editingSupplier.set(supplier);
    this.isFormOpen.set(true);
  }

  closeForm(): void {
    this.isFormOpen.set(false);
    this.editingSupplier.set(null);
  }

  /** Reloads suppliers after a create/edit and selects the saved supplier in the drawer. */
  onSupplierSaved(saved: Supplier): void {
    this.isFormOpen.set(false);
    this.editingSupplier.set(null);
    const weddingId = this.weddingContext.activeWeddingId();
    if (weddingId) {
      this.loadSuppliers(weddingId, this.showArchived(), saved.id);
    }
  }

  /** Closes the drawer and reloads suppliers after archiving one. */
  onSupplierArchived(): void {
    this.selectedSupplier.set(null);
    const weddingId = this.weddingContext.activeWeddingId();
    if (weddingId) {
      this.loadSuppliers(weddingId, this.showArchived());
    }
  }

  /** Refreshes the list (and keeps the current drawer open) after document upload/archive. */
  onDocumentsChanged(): void {
    const weddingId = this.weddingContext.activeWeddingId();
    const selectedId = this.selectedSupplier()?.id;
    if (weddingId) {
      this.loadSuppliers(weddingId, this.showArchived(), selectedId);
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

  private loadSuppliers(weddingId: string, archived: boolean, selectId?: string): void {
    this.isLoading.set(true);
    this.errorMessage.set('');
    const request = archived
      ? this.supplierService.getArchivedSuppliers(weddingId)
      : this.supplierService.getSuppliers(weddingId);

    request.subscribe({
      next: (items) => {
        this.suppliers.set(items);
        if (selectId) {
          this.selectedSupplier.set(items.find((s) => s.id === selectId) ?? null);
        }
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
