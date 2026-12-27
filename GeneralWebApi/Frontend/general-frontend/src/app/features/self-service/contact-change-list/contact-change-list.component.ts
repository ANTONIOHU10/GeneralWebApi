// Path: GeneralWebApi/Frontend/general-frontend/src/app/features/self-service/contact-change-list/contact-change-list.component.ts
import { Component, DestroyRef, computed, inject, signal } from '@angular/core';
import { CommonModule } from '@angular/common';
import { takeUntilDestroyed, toObservable } from '@angular/core/rxjs-interop';
import { RouterModule } from '@angular/router';
import { BehaviorSubject, Observable } from 'rxjs';
import { filter } from 'rxjs/operators';
import {
  BaseAsyncStateComponent,
  BaseButtonComponent,
  BasePaginationComponent,
  BasePrivatePageContainerComponent,
  BasePromptDialogComponent,
  BaseTableComponent,
  PaginationConfig,
  TableColumn,
  TableConfig,
} from '../../../Shared/components/base';
import { DialogService } from '../../../Shared/services';
import { LocalList } from '../../../Shared/utils/local-list';
import { SaveState } from '../../../Shared/utils/save-state';
import { createTranslator } from '../../../Shared/utils/translator';
import { TranslatePipe } from '@core/pipes/translate.pipe';
import {
  ContactChangeService,
  PendingContactChange,
} from '@core/services/contact-change.service';
import { formatAddress } from '../contact-details';

/**
 * New phone numbers and addresses of employees that wait for HR
 */
@Component({
  selector: 'app-contact-change-list',
  standalone: true,
  imports: [
    CommonModule,
    RouterModule,
    BaseAsyncStateComponent,
    BaseButtonComponent,
    BasePaginationComponent,
    BasePrivatePageContainerComponent,
    BasePromptDialogComponent,
    BaseTableComponent,
    TranslatePipe,
  ],
  templateUrl: './contact-change-list.component.html',
  styleUrls: ['./contact-change-list.component.scss'],
})
export class ContactChangeListComponent {
  private contactChangeService = inject(ContactChangeService);
  private dialogService = inject(DialogService);
  private destroyRef = inject(DestroyRef);
  private t = createTranslator();

  readonly state = new SaveState();
  readonly formatAddress = formatAddress;

  // Everything that waits is loaded at once
  list = new LocalList<PendingContactChange>(request => request.employeeName);
  page$ = toObservable(this.list.page);
  loading$ = new BehaviorSubject<boolean>(false);
  error$ = new BehaviorSubject<string | null>(null);

  /** Request whose rejection is being explained in the dialog */
  rejected = signal<PendingContactChange | null>(null);

  tableColumns = computed<TableColumn[]>(() => [
    {
      key: 'employeeName',
      label: this.t('approvals.columns.employee'),
      width: '20%',
      type: 'custom',
      templateKey: 'name', // Matches ContentChild reference name
      sortable: true,
    },
    {
      key: 'requested',
      label: this.t('selfService.approvals.change'),
      width: '44%',
      type: 'custom',
      templateKey: 'type',
    },
    {
      key: 'createdAt',
      label: this.t('leave.columns.requestedAt'),
      width: '14%',
      type: 'date',
      sortable: true,
    },
    {
      key: 'actions',
      label: '',
      width: '22%',
      align: 'right',
      type: 'custom',
      templateKey: 'actions',
    },
  ]);
  readonly tableConfig: TableConfig = {
    showHeader: true,
    showFooter: false, // The page has its own pagination
    showPagination: false,
    showSearch: false,
    showActions: false, // The buttons are in a column
    striped: true,
    hoverable: true,
    serverSidePagination: true,
  };
  readonly paginationConfig: PaginationConfig = {
    compact: true,
    pageSizeOptions: [10, 20, 50],
  };

  rejectDialogConfig = computed(() => ({
    title: this.t('selfService.approvals.rejectTitle'),
    message: this.t('approvals.dialog.rejectMessage'),
    label: this.t('leave.form.reason'),
    placeholder: this.t('approvals.dialog.rejectPlaceholder'),
    confirmText: this.t('approvals.actions.reject'),
    cancelText: this.t('common.cancel'),
    confirmVariant: 'danger' as const,
    icon: 'close',
    required: true,
    maxLength: 500,
    rows: 4,
  }));

  constructor() {
    this.load();
  }

  onApprove(request: PendingContactChange): void {
    this.dialogService
      .confirm({
        title: this.t('selfService.approvals.approveTitle'),
        message: this.t('selfService.approvals.approveMessage', {
          name: request.employeeName,
        }),
        confirmText: this.t('approvals.actions.approve'),
        cancelText: this.t('common.cancel'),
        confirmVariant: 'primary',
        icon: 'check',
      })
      .pipe(filter(Boolean), takeUntilDestroyed(this.destroyRef))
      .subscribe(() =>
        this.decide(this.contactChangeService.approve(request.id), request)
      );
  }

  onReject(reason: string): void {
    const request = this.rejected();
    this.rejected.set(null);
    if (request && reason?.trim()) {
      this.decide(
        this.contactChangeService.reject(request.id, reason.trim()),
        request
      );
    }
  }

  onRetryLoad = () => this.load();

  private decide(
    action: Observable<unknown>,
    request: PendingContactChange
  ): void {
    this.state.save(action, request.employeeName, () =>
      this.list.all.update(requests =>
        requests.filter(({ id }) => id !== request.id)
      )
    );
  }

  private load(): void {
    this.loading$.next(true);
    this.error$.next(null);
    this.contactChangeService
      .getPending()
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: requests => {
          this.list.all.set(requests);
          this.loading$.next(false);
        },
        error: error => {
          this.error$.next(error.message || this.t('selfService.loadFailed'));
          this.loading$.next(false);
        },
      });
  }
}
