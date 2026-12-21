import { Component, EventEmitter, Input, Output } from '@angular/core';
import { TranslatePipe } from '../../../../core/i18n/translate.pipe';
import { Wedding } from '../../../wedding/models/wedding';

/** Standalone dropdown selector emitting the chosen wedding ID when changed. */
@Component({
  selector: 'app-wedding-selector',
  standalone: true,
  imports: [TranslatePipe],
  templateUrl: './wedding-selector.html',
  styleUrl: './wedding-selector.css',
})
export class WeddingSelectorComponent {
  @Input() weddings: Wedding[] = [];
  @Input() selectedWeddingId: string | null = null;

  @Output() weddingSelected = new EventEmitter<string>();

  /** Emits the selected wedding ID when a non-empty option is picked. */
  onWeddingChange(event: Event): void {
    const weddingId = (event.target as HTMLSelectElement).value;
    if (weddingId) {
      this.weddingSelected.emit(weddingId);
    }
  }
}
