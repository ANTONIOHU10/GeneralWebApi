// Path: GeneralWebApi/Frontend/general-frontend/src/app/features/contracts/contract-detail/contract-detail.component.ts
import { Component, computed, effect, inject, signal } from '@angular/core';
import { Router, RouterModule } from '@angular/router';
import { EMPTY, Subscription } from 'rxjs';
import { filter, switchMap, take } from 'rxjs/operators';
import {
  BaseAvatarComponent,
  BaseBadgeComponent,
  BaseButtonComponent,
  BaseDropdownComponent,
  BaseErrorComponent,
  BaseLoadingComponent,
  DropdownItem,
} from '../../../Shared/components/base';
import { DialogService, NotificationService } from '../../../Shared/services';
import { DetailState } from '../../../Shared/utils/detail-state';
import { getInitials } from '../../../Shared/utils/initials';
import { createRouteId } from '../../../Shared/utils/route-id';
import { createTranslator } from '../../../Shared/utils/translator';
import { AuthService } from '@core/services/auth.service';
import { ContractApprovalService } from '@core/services/contract-approval.service';
import { ContractService } from '@core/services/contract.service';
import { EmployeeService } from '@core/services/employee.service';
import { LocaleService } from '@core/services/locale.service';
import { TranslatePipe } from '@core/pipes/translate.pipe';
import { ContractApproval } from 'app/contracts/contract-approvals/contract-approval.model';
import {
  Contract,
  ContractTermIssue,
} from 'app/contracts/contracts/contract.model';
import { Employee } from 'app/contracts/employees/employee.model';
import { ApprovalTimelineComponent } from '../../contract-approvals/approval-timeline/approval-timeline.component';
import { ContractFilesComponent } from '../contract-files/contract-files.component';
import { ContractFormComponent } from '../contract-form/contract-form.component';
import { createIssueText } from '../contract-term-issues';
import {
  getContractStatusLabelKey,
  getContractStatusVariant,
  getContractTypeLabelKey,
} from '../contract-status';

/**
 * Page of one contract: its terms and approval, or the form to edit it
 */
@Component({
  selector: 'app-contract-detail',
  standalone: true,
  imports: [
    RouterModule,
    ApprovalTimelineComponent,
    BaseAvatarComponent,
    BaseBadgeComponent,
    BaseButtonComponent,
    BaseDropdownComponent,
    BaseErrorComponent,
    BaseLoadingComponent,
    ContractFilesComponent,
    ContractFormComponent,
    TranslatePipe,
  ],
  templateUrl: './contract-detail.component.html',
  styleUrls: ['./contract-detail.component.scss'],
})
export class ContractDetailComponent {
  private router = inject(Router);
  private contractService = inject(ContractService);
  private approvalService = inject(ContractApprovalService);
  private employeeService = inject(EmployeeService);
  private dialogService = inject(DialogService);
  private notificationService = inject(NotificationService);
  private localeService = inject(LocaleService);
  private t = createTranslator();

  readonly getInitials = getInitials;
  readonly getIssueText = createIssueText();
  readonly getStatusVariant = getContractStatusVariant;
  readonly getStatusLabelKey = getContractStatusLabelKey;
  readonly getTypeLabelKey = getContractTypeLabelKey;

  // Same rules as the API
  private roles = inject(AuthService).getRolesFromToken();
  readonly canDelete = this.roles.includes('Admin');
  readonly canEdit = this.canDelete || this.roles.includes('Manager');

  private route = createRouteId();
  readonly state = new DetailState<Contract>({
    ...this.route,
    find: id => this.contractService.getContractById(id),
    canEdit: () => this.canEdit,
  });

  employee = signal<Employee | null>(null);
  /** null when there is none, undefined while that is not known */
  approval = signal<ContractApproval | null | undefined>(undefined);

  /** Only for those who can change the contract */
  issues = signal<ContractTermIssue[]>([]);

  heading = computed(() => {
    const contract = this.state.item();
    return contract
      ? this.t('contracts.detail.heading', {
          type: this.t(getContractTypeLabelKey(contract.contractType)),
        })
      : '';
  });

  period = computed(() => {
    const contract = this.state.item();
    if (!contract) return '';
    const end = this.formatDay(contract.endDate);
    return `${this.formatDay(contract.startDate)} – ${end || this.t('contracts.noEndDate')}`;
  });

  job = computed(() =>
    [this.employee()?.position, this.employee()?.department]
      .filter(Boolean)
      .join(' · ')
  );

  /** Also after a rejection, or when the terms changed since the last approval */
  canSubmit = computed(() => {
    const approval = this.approval();
    return (
      this.canEdit &&
      approval !== undefined &&
      approval?.status !== 'Pending' &&
      !(approval && this.state.item()?.status === 'Active')
    );
  });

  menuItems = computed<DropdownItem[]>(() => [
    ...(this.canSubmit() && this.state.item()?.status !== 'Pending'
      ? [
          {
            label: this.t('contracts.tabs.submitApproval'),
            icon: 'send',
            onClick: () => this.submitForApproval(),
          },
        ]
      : []),
    ...(this.canDelete
      ? [
          {
            label: this.t('common.delete'),
            icon: 'delete',
            danger: true,
            onClick: () => this.delete(),
          },
        ]
      : []),
  ]);

  constructor() {
    effect(onCleanup => {
      const contract = this.state.item();
      this.employee.set(null);
      this.approval.set(undefined);
      this.issues.set([]);
      if (!contract) return;

      const requests = new Subscription();
      if (this.canEdit) {
        requests.add(
          this.contractService.checkContract(contract.id).subscribe({
            next: issues => this.issues.set(issues),
            error: () => this.issues.set([]), // The page works without them
          })
        );
      }
      requests.add(
        this.employeeService
          .getEmployeeById(String(contract.employeeId))
          .subscribe({
            next: employee => this.employee.set(employee),
            error: () => this.employee.set(null), // The name is in the contract
          })
      );
      requests.add(
        this.approvalService
          .getApprovalHistory(Number(contract.id))
          .pipe(
            switchMap(([step]) => {
              if (!step) {
                this.approval.set(null);
                return EMPTY;
              }
              return this.approvalService.getApprovalById(
                step.contractApprovalId
              );
            })
          )
          .subscribe({
            next: approval => this.approval.set(approval),
            error: () => this.approval.set(undefined),
          })
      );
      onCleanup(() => requests.unsubscribe());
    });
  }

  onSaved(): void {
    this.state.editing.set(false);
    this.state.load();
  }

  formatDay(day?: string | null): string {
    return day ? this.localeService.formatDay(day, 'long') : '';
  }

  formatSalary(salary?: number | null): string {
    return salary ? this.localeService.formatAmount(salary) : '—';
  }

  submitForApproval(): void {
    this.router.navigate(['/private/contracts'], {
      queryParams: { view: 'submit', contractId: this.state.item()!.id },
    });
  }

  private delete(): void {
    const contract = this.state.item()!;
    const name = contract.employeeName || `#${contract.employeeId}`;
    this.dialogService
      .confirm({
        title: this.t('common.deleteConfirm.title'),
        message: this.t('contracts.delete.confirmMessage', { name }),
        confirmText: this.t('common.delete'),
        cancelText: this.t('common.cancel'),
        confirmVariant: 'danger',
        icon: 'warning',
      })
      .pipe(
        take(1),
        filter(Boolean),
        switchMap(() => this.contractService.deleteContract(contract.id))
      )
      .subscribe({
        next: () => {
          this.notificationService.success(this.t('common.deleted'), name, {
            duration: 3000,
          });
          this.router.navigate(['/private/contracts'], { replaceUrl: true });
        },
        error: error =>
          this.notificationService.error(
            this.t('common.deleteFailed'),
            error.message || name,
            { duration: 5000 }
          ),
      });
  }
}
