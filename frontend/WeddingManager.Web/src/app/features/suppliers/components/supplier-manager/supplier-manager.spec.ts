import { signal } from '@angular/core';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { of } from 'rxjs';
import { vi } from 'vitest';
import { WeddingRole } from '../../../../core/auth/auth.models';
import { I18nService } from '../../../../core/i18n/i18n.service';
import { WeddingContextService } from '../../../wedding/services/wedding-context.service';
import { Supplier, SupplierCategory, SupplierStatus } from '../../models/supplier';
import { SupplierService } from '../../services/supplier';
import { SupplierManagerComponent } from './supplier-manager';

describe('SupplierManagerComponent', () => {
  const weddingId = 'w-1';

  const activeSuppliers: Supplier[] = [
    {
      id: 's-1',
      weddingId,
      name: 'Villa Jardim',
      email: 'hello@villajardim.com',
      phoneNumber: '555-0101',
      description: 'Garden estate venue',
      status: SupplierStatus.Quoted,
      category: SupplierCategory.Venue,
      createdAt: '2026-01-01T00:00:00Z',
      isArchived: false,
      archivedAt: null,
      documents: [],
    },
    {
      id: 's-2',
      weddingId,
      name: 'Atelier Flora',
      email: 'oi@atelierflora.com',
      phoneNumber: null,
      description: 'Botanical florals',
      status: SupplierStatus.Booked,
      category: SupplierCategory.FloralsAndDecor,
      createdAt: '2026-01-02T00:00:00Z',
      isArchived: false,
      archivedAt: null,
      documents: [],
    },
    {
      id: 's-3',
      weddingId,
      name: 'Estudio Luz',
      email: 'luz@example.com',
      phoneNumber: null,
      description: 'Editorial photography',
      status: SupplierStatus.Researching,
      category: SupplierCategory.Photography,
      createdAt: '2026-01-03T00:00:00Z',
      isArchived: false,
      archivedAt: null,
      documents: [],
    },
  ];

  const archivedSuppliers: Supplier[] = [
    {
      id: 's-arch-1',
      weddingId,
      name: 'Old Terrace Venue',
      email: 'old@terrace.com',
      phoneNumber: null,
      description: 'Previously considered venue',
      status: SupplierStatus.Researching,
      category: SupplierCategory.Venue,
      createdAt: '2025-12-01T00:00:00Z',
      isArchived: true,
      archivedAt: '2026-01-10T00:00:00Z',
      documents: [],
    },
  ];

  let fixture: ComponentFixture<SupplierManagerComponent>;
  let component: SupplierManagerComponent;
  let supplierServiceSpy: {
    getSuppliers: ReturnType<typeof vi.fn>;
    getArchivedSuppliers: ReturnType<typeof vi.fn>;
  };

  beforeEach(async () => {
    supplierServiceSpy = {
      getSuppliers: vi.fn().mockReturnValue(of(activeSuppliers)),
      getArchivedSuppliers: vi.fn().mockReturnValue(of(archivedSuppliers)),
    };

    await TestBed.configureTestingModule({
      imports: [SupplierManagerComponent],
      providers: [
        provideRouter([]),
        { provide: SupplierService, useValue: supplierServiceSpy },
        {
          provide: WeddingContextService,
          useValue: {
            activeWeddingId: signal<string | null>(weddingId),
            currentUserRole: signal<WeddingRole | null>(WeddingRole.Owner),
          },
        },
      ],
    }).compileComponents();

    await TestBed.inject(I18nService).setLanguage('en');
    fixture = TestBed.createComponent(SupplierManagerComponent);
    component = fixture.componentInstance;
    fixture.detectChanges();
  });

  it('renders the calm 3-control toolbar without an Active pill, exposed filters, badge, chips, or archived banner', () => {
    const el: HTMLElement = fixture.nativeElement;
    const toolbar = el.querySelector('.suppliers-toolbar')!;

    expect(toolbar.querySelector('.search-input-with-icon')).not.toBeNull();
    expect(toolbar.querySelector('.filter-trigger')).not.toBeNull();
    expect(toolbar.querySelector('.archive-ghost-btn')).not.toBeNull();

    expect(toolbar.textContent).not.toContain('Active');
    expect(toolbar.querySelector('.filter-popover')).toBeNull();
    expect(toolbar.querySelector('.filter-count-badge')).toBeNull();
    expect(toolbar.querySelector('.active-filter-chips')).toBeNull();
    expect(el.querySelector('.archived-banner')).toBeNull();
    expect(el.querySelectorAll('.supplier-row').length).toBe(3);
  });

  it('opens the Filters popover, filters by status and category, shows badge count and removable chips', () => {
    const el: HTMLElement = fixture.nativeElement;
    const trigger = el.querySelector('.filter-trigger') as HTMLButtonElement;
    trigger.click();
    fixture.detectChanges();

    const popover = el.querySelector('.filter-popover') as HTMLElement;
    expect(popover).not.toBeNull();

    const quotedPill = Array.from(popover.querySelectorAll('.pill-button')).find((b) =>
      b.textContent?.includes('Quoted'),
    ) as HTMLButtonElement;
    quotedPill.click();

    const categorySelect = popover.querySelector('#supplier-category-filter') as HTMLSelectElement;
    categorySelect.value = String(SupplierCategory.Venue);
    categorySelect.dispatchEvent(new Event('change'));
    fixture.detectChanges();

    expect(el.querySelector('.filter-count-badge')?.textContent?.trim()).toBe('2');
    expect(el.querySelectorAll('.supplier-row').length).toBe(1);
    expect(el.querySelector('.supplier-row')?.textContent).toContain('Villa Jardim');

    const chips = Array.from(el.querySelectorAll('.filter-chip')) as HTMLButtonElement[];
    expect(chips.length).toBe(2);
    expect(chips[0].textContent).toContain('Status: Quoted');
    expect(chips[1].textContent).toContain('Category: Venue');
    expect(el.querySelector('.filter-clear-all')).not.toBeNull();

    // Remove just the status chip -> badge drops to 1 and category filter remains active.
    chips[0].click();
    fixture.detectChanges();

    expect(component.statusFilter()).toBe('all');
    expect(component.categoryFilter()).toBe(SupplierCategory.Venue);
    expect(el.querySelector('.filter-count-badge')?.textContent?.trim()).toBe('1');
    expect(el.querySelectorAll('.filter-chip').length).toBe(1);

    // Clear all removes the remaining chip and badge.
    (el.querySelector('.filter-clear-all') as HTMLButtonElement).click();
    fixture.detectChanges();

    expect(el.querySelector('.filter-count-badge')).toBeNull();
    expect(el.querySelector('.active-filter-chips')).toBeNull();
    expect(el.querySelectorAll('.supplier-row').length).toBe(3);

    // Re-open popover and verify Clear filters inside popover resets filters too.
    trigger.click();
    fixture.detectChanges();
    const reopenedPopover = el.querySelector('.filter-popover') as HTMLElement;
    const reopenedQuotedPill = Array.from(reopenedPopover.querySelectorAll('.pill-button')).find(
      (b) => b.textContent?.includes('Quoted'),
    ) as HTMLButtonElement;
    reopenedQuotedPill.click();
    fixture.detectChanges();
    expect(component.activeFilterCount()).toBe(1);

    (reopenedPopover.querySelector('.filter-popover-clear') as HTMLButtonElement).click();
    fixture.detectChanges();
    expect(component.activeFilterCount()).toBe(0);
    expect(el.querySelector('.active-filter-chips')).toBeNull();
  });

  it('closes the popover on Escape and click-outside, prioritizing the create modal on Escape', () => {
    const el: HTMLElement = fixture.nativeElement;
    const trigger = el.querySelector('.filter-trigger') as HTMLButtonElement;

    // Escape closes open popover.
    trigger.click();
    fixture.detectChanges();
    expect(el.querySelector('.filter-popover')).not.toBeNull();

    document.dispatchEvent(new KeyboardEvent('keydown', { key: 'Escape' }));
    fixture.detectChanges();
    expect(el.querySelector('.filter-popover')).toBeNull();

    // Click outside closes open popover.
    trigger.click();
    fixture.detectChanges();
    expect(el.querySelector('.filter-popover')).not.toBeNull();

    document.body.click();
    fixture.detectChanges();
    expect(el.querySelector('.filter-popover')).toBeNull();

    // When create modal is open, Escape closes only the modal.
    component.isFilterPopoverOpen.set(true);
    component.isFormOpen.set(true);
    fixture.detectChanges();

    document.dispatchEvent(new KeyboardEvent('keydown', { key: 'Escape' }));
    fixture.detectChanges();
    expect(component.isFormOpen()).toBe(false);
    expect(component.isFilterPopoverOpen()).toBe(true);
  });

  it('toggles Archived view with read-only banner, hides Add Supplier, and returns via Back button', () => {
    const el: HTMLElement = fixture.nativeElement;
    expect(el.querySelector('.page-head-actions')).not.toBeNull();

    const archiveBtn = el.querySelector('.archive-ghost-btn') as HTMLButtonElement;
    archiveBtn.click();
    fixture.detectChanges();

    expect(supplierServiceSpy.getArchivedSuppliers).toHaveBeenCalledWith(weddingId);
    expect(component.showArchived()).toBe(true);
    expect(el.querySelector('.page-head-actions')).toBeNull();

    const banner = el.querySelector('.archived-banner') as HTMLElement;
    expect(banner).not.toBeNull();
    expect(banner.textContent).toContain('Viewing archived suppliers (read-only)');
    expect(el.querySelectorAll('.supplier-row').length).toBe(1);
    expect(el.querySelector('.supplier-row')?.textContent).toContain('Old Terrace Venue');

    const backBtn = banner.querySelector('.archived-banner-back') as HTMLButtonElement;
    backBtn.click();
    fixture.detectChanges();

    expect(component.showArchived()).toBe(false);
    expect(el.querySelector('.archived-banner')).toBeNull();
    expect(el.querySelector('.page-head-actions')).not.toBeNull();
    expect(el.querySelectorAll('.supplier-row').length).toBe(3);
  });
});
