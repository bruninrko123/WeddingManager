import { DatePipe } from '@angular/common';
import { ChangeDetectorRef, Component, OnInit, inject } from '@angular/core';
import { Router, RouterLink } from '@angular/router';
import { AuthService } from '../../../../core/auth/auth.service';
import { WeddingPermissionService } from '../../../../core/auth/wedding-permission.service';
import { Wedding } from '../../models/wedding';
import { WeddingContextService } from '../../services/wedding-context.service';
import { WeddingForm } from '../wedding-form/wedding-form';

@Component({
  selector: 'app-wedding-hub',
  imports: [DatePipe, RouterLink, WeddingForm],
  templateUrl: './wedding-hub.html',
  styleUrl: './wedding-hub.css',
})
export class WeddingHubComponent implements OnInit {
  readonly authService = inject(AuthService);
  readonly weddingContext = inject(WeddingContextService);
  readonly permissionService = inject(WeddingPermissionService);
  private readonly router = inject(Router);
  private readonly changeDetector = inject(ChangeDetectorRef);

  isCreateOpen = false;

  ngOnInit(): void {
    this.weddingContext.loadWeddings().subscribe({
      next: () => this.changeDetector.markForCheck(),
      error: () => this.changeDetector.markForCheck(),
    });
  }

  onWeddingCreated(weddingId: string): void {
    this.isCreateOpen = false;
    void this.router.navigate(['/weddings', weddingId, 'overview']);
  }

  signOut(): void {
    this.weddingContext.clear();
    this.authService.logout(true);
  }

  getCountdownLabel(wedding: Wedding): string {
    if (!wedding.weddingDate) return 'Date to be set';
    const today = new Date();
    today.setHours(0, 0, 0, 0);
    const target = new Date(`${wedding.weddingDate}T00:00:00`);
    const diffDays = Math.round((target.getTime() - today.getTime()) / (1000 * 60 * 60 * 24));
    if (diffDays > 1) return `${diffDays} days to go`;
    if (diffDays === 1) return '1 day to go';
    if (diffDays === 0) return 'Today';
    return 'Celebrated';
  }
}
