// Path: GeneralWebApi/Frontend/general-frontend/src/app/features/contracts/contract-card/contract-card.component.ts
import { Component, Input, Output, EventEmitter, inject } from '@angular/core';
import { CommonModule } from '@angular/common';
import { Contract } from 'app/contracts/contracts/contract.model';
import {
  BaseCardComponent,
  BaseBadgeComponent,
  BaseButtonComponent,
} from '../../../Shared/components/base';
import { TranslatePipe } from '@core/pipes/translate.pipe';
import { LocaleService } from '@core/services/locale.service';
import {
  getContractStatusLabelKey,
  getContractStatusVariant,
  getContractTypeLabelKey,
} from '../contract-status';

/**
 * ContractCardComponent - Display component for contract information
 *
 * This is a presentational component that:
 * - Displays contract information in a card format
 * - Emits events for user actions (edit, delete, view)
 * - Does NOT handle business logic or confirmations
 * - Parent component (ContractListComponent) handles confirmations via DialogService
 */

@Component({
  selector: 'app-contract-card',
  standalone: true,
  imports: [
    CommonModule,
    BaseCardComponent,
    BaseBadgeComponent,
    BaseButtonComponent,
    TranslatePipe,
  ],
  templateUrl: './contract-card.component.html',
  styleUrls: ['./contract-card.component.scss'],
})
export class ContractCardComponent {
  private localeService = inject(LocaleService);

  @Input() contract!: Contract;
  @Input() showActions = true;

  @Output() edit = new EventEmitter<Contract>();
  @Output() delete = new EventEmitter<Contract>();
  @Output() view = new EventEmitter<Contract>();

  readonly getStatusVariant = getContractStatusVariant;
  readonly getStatusLabelKey = getContractStatusLabelKey;
  readonly getTypeLabelKey = getContractTypeLabelKey;

  onEdit(): void {
    this.edit.emit(this.contract);
  }

  onDelete(): void {
    this.delete.emit(this.contract);
  }

  onView(): void {
    this.view.emit(this.contract);
  }

  formatDate(dateString: string | null | undefined): string {
    return dateString ? this.localeService.formatDay(dateString) : '—';
  }

  formatCurrency(amount: number | null | undefined): string {
    return amount ? this.localeService.formatAmount(amount) : '—';
  }
}
