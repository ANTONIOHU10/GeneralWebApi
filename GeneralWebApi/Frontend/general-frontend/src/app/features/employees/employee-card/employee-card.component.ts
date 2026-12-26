// Path: GeneralWebApi/Frontend/general-frontend/src/app/features/employees/employee-card/employee-card.component.ts
import { Component, Input, Output, EventEmitter } from '@angular/core';
import { CommonModule } from '@angular/common';
import { Employee } from 'app/contracts/employees/employee.model';
import {
  BaseCardComponent,
  BaseAvatarComponent,
  BaseBadgeComponent,
  BaseButtonComponent,
} from '../../../Shared/components/base';
import { TranslatePipe } from '@core/pipes/translate.pipe';
import { getStatusLabelKey, getStatusVariant } from '../employee-status';

/**
 * EmployeeCardComponent - Display component for employee information
 *
 * This is a presentational component that:
 * - Displays employee information in a card format
 * - Emits events for user actions (edit, delete, view)
 * - Does NOT handle business logic or confirmations
 * - Parent component (EmployeeListComponent) handles confirmations via DialogService
 */

@Component({
  selector: 'app-employee-card',
  standalone: true,
  imports: [
    CommonModule,
    BaseCardComponent,
    BaseAvatarComponent,
    BaseBadgeComponent,
    BaseButtonComponent,
    TranslatePipe,
  ],
  templateUrl: './employee-card.component.html',
  styleUrls: ['./employee-card.component.scss'],
})
export class EmployeeCardComponent {
  @Input() employee!: Employee;
  @Input() showActions = true;

  readonly getStatusVariant = getStatusVariant;
  readonly getStatusLabelKey = getStatusLabelKey;

  @Output() edit = new EventEmitter<Employee>();
  @Output() delete = new EventEmitter<Employee>();
  @Output() view = new EventEmitter<Employee>();

  onEdit(): void {
    this.edit.emit(this.employee);
  }

  onDelete(): void {
    this.delete.emit(this.employee);
  }

  onView(): void {
    this.view.emit(this.employee);
  }

  getFullName(): string {
    return `${this.employee.firstName} ${this.employee.lastName}`;
  }

  getInitials(): string {
    return `${this.employee.firstName.charAt(0)}${this.employee.lastName.charAt(0)}`.toUpperCase();
  }

  getStatusClass(): string {
    return `status-${this.employee.status}`;
  }

  getStatusBorderStyle(): string {
    const statusColors: Record<string, string> = {
      active: 'var(--color-success-500)',
      inactive: 'var(--text-tertiary)',
      onleave: 'var(--color-warning-500)',
      terminated: 'var(--color-error-500)',
    };

    const color = statusColors[this.employee.status?.toLowerCase() || 'active'];
    return `border-left: 4px solid ${color};`;
  }
}
