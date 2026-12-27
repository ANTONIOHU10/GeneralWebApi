// Path: GeneralWebApi/Frontend/general-frontend/src/app/features/data-retention/data-retention-list.component.ts
import { Component, DestroyRef, computed, inject, signal } from '@angular/core';
import { CommonModule } from '@angular/common';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { BehaviorSubject, Observable, Subscription } from 'rxjs';
import { filter, finalize, take } from 'rxjs/operators';
import {
  BaseAsyncStateComponent,
  BaseAvatarComponent,
  BaseBadgeComponent,
  BaseButtonComponent,
  BasePaginationComponent,
  BasePrivatePageContainerComponent,
  BasePromptDialogComponent,
  BaseTableComponent,
  PaginationConfig,
  TableColumn,
  TableConfig,
} from '../../Shared/components/base';
import { DialogService, NotificationService } from '../../Shared/services';
import { getInitials } from '../../Shared/utils/initials';
import { createTranslator } from '../../Shared/utils/translator';
import { TranslatePipe } from '@core/pipes/translate.pipe';
import {
  DataRetentionRow,
  DataRetentionService,
} from '@core/services/data-retention.service';

/**
 * Former employees whose data need not be kept any more. An admin confirms each one
 */
@Component({
  selector: 'app-data-retention-list',
  standalone: true,
  imports: [
    CommonModule,
    BaseAsyncStateComponent,
    BaseAvatarComponent,
    BaseBadgeComponent,
    BaseButtonComponent,
    BasePaginationComponent,
    BasePrivatePageContainerComponent,
    BasePromptDialogComponent,
    BaseTableComponent,
    TranslatePipe,
  ],
  templateUrl: './data-retention-list.component.html',
  styleUrls: ['./data-retention-list.component.scss'],
})
export class DataRetentionListComponent {
  private retentionService = inject(DataRetentionService);
  private dialogService = inject(DialogService);
  private notificationService = inject(NotificationService);
  private destroyRef = inject(DestroyRef);
  private loadRequest?: Subscription;
  private t = createTranslator();

  readonly getInitials = getInitials;

  rows$ = new BehaviorSubject<DataRetentionRow[]>([]);
  loading$ = new BehaviorSubject<boolean>(false);
  error$ = new BehaviorSubject<string | null>(null);
  saving = signal(false);
  /** Person for whom the reason of a hold is being typed */
  held = signal<DataRetentionRow | null>(null);

  totalItems = signal(0);
  currentPage = signal(1);
  pageSize = signal(10);
  totalPages = computed(() =>
    Math.max(1, Math.ceil(this.totalItems() / this.pageSize()))
  );
  readonly paginationConfig: PaginationConfig = {
    compact: true,
    pageSizeOptions: [10, 20, 50],
  };

  holdDialogConfig = computed(() => ({
    title: this.t('dataRetention.hold.title'),
    message: this.t('dataRetention.hold.message', {
      name: this.held()?.employeeName ?? '',
    }),
    label: this.t('dataRetention.hold.reason'),
    placeholder: this.t('dataRetention.hold.placeholder'),
    confirmText: this.t('dataRetention.hold.action'),
    cancelText: this.t('common.cancel'),
    confirmVariant: 'primary' as const,
    icon: 'lock',
    required: true,
    maxLength: 500,
    rows: 3,
  }));

  tableColumns = computed<TableColumn[]>(() => [
    {
      key: 'employeeName',
      label: this.t('contracts.columns.employee'),
      width: '26%',
      type: 'custom',
      templateKey: 'name', // Matches ContentChild reference name
    },
    {
      key: 'leftOn',
      label: this.t('dataRetention.leftOn'),
      width: '20%',
      type: 'date',
    },
    {
      key: 'step',
      label: this.t('dataRetention.due'),
      width: '24%',
      type: 'custom',
      templateKey: 'status',
    },
    {
      key: 'actions',
      label: '',
      width: '30%',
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
    showActions: false, // The actions are a column of their own
    striped: true,
    hoverable: true,
    serverSidePagination: true,
  };

  constructor() {
    this.load();
  }

  onPageChange(page: number): void {
    this.currentPage.set(page);
    this.load();
  }

  onPageSizeChange(pageSize: number): void {
    this.pageSize.set(pageSize);
    this.onPageChange(1);
  }

  onRetryLoad = () => this.load();

  onCleanUp(row: DataRetentionRow): void {
    this.dialogService
      .confirm({
        title: this.t(`dataRetention.steps.${row.step}`),
        message: this.t(`dataRetention.confirm.${row.step}`, {
          name: row.employeeName,
        }),
        confirmText: this.t(`dataRetention.actions.${row.step}`),
        cancelText: this.t('common.cancel'),
        confirmVariant: 'danger',
        icon: 'warning',
      })
      .pipe(take(1), filter(Boolean))
      .subscribe(() =>
        this.save(
          this.retentionService.cleanUp(row.employeeId, row.step),
          ({ filesLeft }) => {
            if (filesLeft) {
              this.notificationService.warning(
                this.t('dataRetention.done'),
                this.t('dataRetention.filesLeft', { count: filesLeft }),
                { duration: 10000 }
              );
            } else {
              this.showSuccess('dataRetention.done', row);
            }
          }
        )
      );
  }

  onHold(reason: string): void {
    const row = this.held();
    this.held.set(null);
    if (row) this.setHold(row, reason.trim());
  }

  onEndHold(row: DataRetentionRow): void {
    this.setHold(row, null);
  }

  private setHold(row: DataRetentionRow, reason: string | null): void {
    this.save(this.retentionService.setHold(row.employeeId, reason), () =>
      this.showSuccess(
        reason ? 'dataRetention.hold.saved' : 'dataRetention.hold.ended',
        row
      )
    );
  }

  private showSuccess(titleKey: string, row: DataRetentionRow): void {
    this.notificationService.success(this.t(titleKey), `#${row.employeeId}`, {
      duration: 3000,
    });
  }

  private save<T>(request: Observable<T>, done: (result: T) => void): void {
    this.saving.set(true);
    request.pipe(finalize(() => this.saving.set(false))).subscribe({
      next: result => {
        done(result);
        this.load();
      },
      error: error => {
        this.notificationService.error(
          this.t('dataRetention.failed'),
          error.message,
          { duration: 5000 }
        );
        this.load(); // The list may be out of date
      },
    });
  }

  private load(): void {
    this.loading$.next(true);
    this.error$.next(null);
    this.loadRequest?.unsubscribe();
    this.loadRequest = this.retentionService
      .getDue(this.currentPage(), this.pageSize())
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: ({ items, totalCount }) => {
          this.totalItems.set(totalCount);
          // The last row of the last page is gone
          if (!items.length && this.currentPage() > this.totalPages()) {
            this.onPageChange(this.totalPages());
            return;
          }
          this.rows$.next(items);
          this.loading$.next(false);
        },
        error: error => {
          this.error$.next(error.message || this.t('dataRetention.failed'));
          this.loading$.next(false);
        },
      });
  }
}
