// Path: GeneralWebApi/Frontend/general-frontend/src/app/features/tasks/task-list.component.ts
import {
  Component,
  OnInit,
  OnDestroy,
  computed,
  inject,
  signal,
} from '@angular/core';
import { CommonModule } from '@angular/common';
import { FormsModule } from '@angular/forms';
import { toObservable } from '@angular/core/rxjs-interop';
import { BehaviorSubject, Subject, Subscription } from 'rxjs';
import {
  distinctUntilChanged,
  filter,
  finalize,
  switchMap,
  takeUntil,
} from 'rxjs/operators';
import { Task } from 'app/contracts/tasks/task.model';
import { TaskService } from '@core/services/task.service';
import { LocaleService } from '@core/services/locale.service';
import { TranslatePipe } from '@core/pipes/translate.pipe';
import { TranslationService } from '@core/services/translation.service';
import { getDaysPast } from '@core/utils/date.util';
import { DialogService, NotificationService } from '../../Shared/services';
import { LocalList } from '../../Shared/utils/local-list';
import {
  BadgeVariant,
  BaseAsyncStateComponent,
  BaseBadgeComponent,
  BaseButtonComponent,
  BasePaginationComponent,
  BasePrivatePageContainerComponent,
  BaseSearchComponent,
  BaseSelectComponent,
  BaseTableComponent,
  BaseTabsComponent,
  PaginationConfig,
  SearchConfig,
  SelectOption,
  TabItem,
  TableAction,
  TableColumn,
  TableConfig,
} from '../../Shared/components/base';
import {
  TaskFormComponent,
  TaskFormValue,
} from './task-form/task-form.component';
import { TASK_PRIORITIES, TASK_STATUSES } from './task-options';

interface TaskRow extends Task {
  priorityRank: number;
  dueSort: string; // Tasks without a date come last
  daysLate: number | null; // Null: no date or nothing left to do
}

@Component({
  selector: 'app-task-list',
  standalone: true,
  imports: [
    CommonModule,
    FormsModule,
    BaseAsyncStateComponent,
    BaseBadgeComponent,
    BaseButtonComponent,
    BasePaginationComponent,
    BasePrivatePageContainerComponent,
    BaseSearchComponent,
    BaseSelectComponent,
    BaseTableComponent,
    BaseTabsComponent,
    TaskFormComponent,
    TranslatePipe,
  ],
  templateUrl: './task-list.component.html',
  styleUrls: ['./task-list.component.scss'],
})
export class TaskListComponent implements OnInit, OnDestroy {
  private taskService = inject(TaskService);
  private dialogService = inject(DialogService);
  private notificationService = inject(NotificationService);
  private translationService = inject(TranslationService);
  private localeService = inject(LocaleService);
  private destroy$ = new Subject<void>();
  private loadRequest?: Subscription;

  // All tasks of the user are loaded at once
  status = signal('all');
  priority = signal('');
  list = new LocalList<TaskRow>(
    task => `${task.title} ${task.description ?? ''}`,
    task =>
      (this.status() === 'all' || task.status === this.status()) &&
      (!this.priority() || task.priority === this.priority())
  );
  page$ = toObservable(this.list.page);
  loading$ = new BehaviorSubject<boolean>(false);
  error$ = new BehaviorSubject<string | null>(null);

  // Form of a new or an existing task
  view = signal<'list' | 'form'>('list');
  editedTask = signal<Task | null>(null);
  saving = signal(false);
  savingId = signal<string | null>(null); // Task whose checkbox was clicked

  viewTitle = computed(() => {
    if (this.view() === 'list') return 'tasks.title';
    return this.editedTask() ? 'tasks.editTask' : 'tasks.newTask';
  });

  private tabLabels = signal<TabItem[]>([]);
  statusTabs = computed(() =>
    this.tabLabels().map(tab => ({
      ...tab,
      badge: this.list
        .all()
        .filter(({ status }) => tab.id === 'all' || status === tab.id).length,
    }))
  );

  searchConfig: SearchConfig = {};
  priorityOptions: SelectOption[] = [];

  paginationConfig: PaginationConfig = {
    compact: true,
    pageSizeOptions: [10, 20, 50],
  };

  tableColumns: TableColumn[] = [];
  tableActions: TableAction[] = [];
  tableConfig: TableConfig = {
    showHeader: true,
    showFooter: false, // The page has its own pagination
    showPagination: false,
    showSearch: false,
    showActions: true,
    striped: true,
    hoverable: true,
    serverSidePagination: true,
    actionsMenu: true,
  };

  ngOnInit(): void {
    // Wait for translations to load before initializing the texts
    this.translationService
      .getTranslationsLoaded$()
      .pipe(
        distinctUntilChanged(),
        filter(loaded => loaded),
        takeUntil(this.destroy$)
      )
      .subscribe(() => {
        this.initializeTexts();
        this.initializeTable();
      });

    this.loadTasks();
  }

  ngOnDestroy(): void {
    this.destroy$.next();
    this.destroy$.complete();
  }

  /**
   * Initialize the tabs, search and filter with translations
   */
  private initializeTexts(): void {
    const t = (key: string) => this.translationService.translate(key);
    this.tabLabels.set(
      ['all', ...TASK_STATUSES].map(id => ({
        id,
        label: t(id === 'all' ? 'tasks.statusAll' : `tasks.status${id}`),
      }))
    );
    this.searchConfig = {
      placeholder: t('tasks.searchPlaceholder'),
      debounceTime: 300,
      minLength: 1,
      showClearButton: true,
      showSearchButton: true,
    };
    this.priorityOptions = [
      { value: '', label: t('tasks.anyPriority') },
      ...TASK_PRIORITIES.map(value => ({
        value,
        label: t(`tasks.priority${value}`),
      })),
    ];
  }

  /**
   * Initialize table columns and actions with translations
   */
  private initializeTable(): void {
    const t = (key: string) => this.translationService.translate(key);
    this.tableColumns = [
      {
        key: 'title',
        label: t('tasks.columns.task'),
        width: '46%',
        type: 'custom',
        templateKey: 'name', // Matches ContentChild reference name
        sortable: true,
      },
      {
        key: 'status',
        label: t('tasks.status'),
        width: '17%',
        type: 'custom',
        templateKey: 'status',
        sortable: true,
      },
      {
        key: 'priorityRank',
        label: t('tasks.priority'),
        width: '14%',
        type: 'custom',
        templateKey: 'priority',
        sortable: true,
      },
      {
        key: 'dueSort',
        label: t('tasks.columns.due'),
        width: '17%',
        type: 'custom',
        templateKey: 'date',
        sortable: true,
      },
    ];

    this.tableActions = [
      {
        label: t('table.actions.edit'),
        icon: 'edit',
        onClick: (task: unknown) => this.onEditTask(task as Task),
      },
      {
        label: t('table.actions.delete'),
        icon: 'delete',
        variant: 'danger',
        onClick: (task: unknown) => this.onDeleteTask(task as Task),
      },
    ];
  }

  loadTasks(): void {
    this.loading$.next(true);
    this.error$.next(null);

    this.loadRequest?.unsubscribe();
    this.loadRequest = this.taskService
      .getAllTasks()
      .pipe(
        takeUntil(this.destroy$),
        finalize(() => this.loading$.next(false))
      )
      .subscribe({
        next: tasks =>
          this.list.all.set(
            tasks.map(task => this.toRow(task)).sort(byUrgency)
          ),
        error: error =>
          this.error$.next(error.message || 'Failed to load tasks'),
      });
  }

  private toRow(task: Task): TaskRow {
    const isOpen = task.status === 'Pending' || task.status === 'InProgress';
    return {
      ...task,
      priorityRank: TASK_PRIORITIES.indexOf(task.priority),
      dueSort: task.dueDate ?? '9999',
      daysLate: task.dueDate && isOpen ? getDaysPast(task.dueDate) : null,
    };
  }

  onStatusChange(status: string): void {
    this.status.set(status);
    this.list.goToPage(1);
  }

  onPriorityChange(priority: string): void {
    this.priority.set(priority);
    this.list.goToPage(1);
  }

  onRowClick(task: unknown): void {
    this.onEditTask(task as Task);
  }

  onNewTask = (): void => {
    this.editedTask.set(null);
    this.view.set('form');
  };

  onEditTask(task: Task): void {
    this.editedTask.set(task);
    this.view.set('form');
  }

  showList(): void {
    this.view.set('list');
  }

  /**
   * Save the form as a new task or as changes of the edited one
   */
  onSave(value: TaskFormValue): void {
    const task = this.editedTask();
    this.saving.set(true);
    (task
      ? this.taskService.changeTask(task.id, value)
      : this.taskService.createTask(value)
    )
      .pipe(
        takeUntil(this.destroy$),
        finalize(() => this.saving.set(false))
      )
      .subscribe({
        next: () => {
          this.notificationService.success(
            this.translationService.translate('tasks.saved'),
            value.title,
            { duration: 3000 }
          );
          this.showList();
          this.loadTasks();
        },
        error: error => this.showSaveError(error),
      });
  }

  onToggleCompleted(task: Task, event: Event): void {
    const checkbox = event.target as HTMLInputElement;
    this.savingId.set(task.id);
    this.taskService
      .changeTask(task.id, {
        status: checkbox.checked ? 'Completed' : 'Pending',
      })
      .pipe(
        takeUntil(this.destroy$),
        finalize(() => this.savingId.set(null))
      )
      .subscribe({
        next: changed =>
          this.list.all.update(tasks =>
            tasks.map(other =>
              other.id === task.id ? this.toRow(changed) : other
            )
          ),
        error: error => {
          checkbox.checked = !checkbox.checked;
          this.showSaveError(error);
        },
      });
  }

  onDeleteTask(task: Task): void {
    this.dialogService
      .confirmDelete(
        this.translationService.translate('tasks.delete.confirmMessage', {
          title: task.title,
        })
      )
      .pipe(
        filter((confirmed: boolean) => confirmed),
        switchMap(() => this.taskService.deleteTask(task.id)),
        takeUntil(this.destroy$)
      )
      .subscribe({
        next: () =>
          this.list.all.update(tasks =>
            tasks.filter(({ id }) => id !== task.id)
          ),
        error: error =>
          this.notificationService.error(
            this.translationService.translate('tasks.deleteFailed'),
            error.message,
            { duration: 5000 }
          ),
      });
  }

  private showSaveError(error: Error): void {
    this.notificationService.error(
      this.translationService.translate('tasks.saveFailed'),
      error.message,
      { duration: 5000 }
    );
  }

  getStatusVariant(status: Task['status']): BadgeVariant {
    switch (status) {
      case 'InProgress':
        return 'primary';
      case 'Completed':
        return 'success';
      default:
        return 'secondary';
    }
  }

  getDueText({ dueDate, daysLate }: TaskRow): string {
    if (!dueDate) return this.translationService.translate('tasks.due.none');
    if (daysLate === null || daysLate < 0) {
      return this.localeService.formatDay(dueDate);
    }
    if (daysLate === 0) {
      return this.translationService.translate('tasks.due.today');
    }
    return this.translationService.translate(
      daysLate === 1 ? 'tasks.due.oneDayLate' : 'tasks.due.daysLate',
      { count: daysLate }
    );
  }

  onRetryLoad = (): void => this.loadTasks();
}

/** Open tasks first, then by date and priority */
function byUrgency(a: TaskRow, b: TaskRow): number {
  const isClosed = ({ status }: TaskRow) =>
    Number(status === 'Completed' || status === 'Cancelled');
  return (
    isClosed(a) - isClosed(b) ||
    a.dueSort.localeCompare(b.dueSort) ||
    a.priorityRank - b.priorityRank
  );
}
