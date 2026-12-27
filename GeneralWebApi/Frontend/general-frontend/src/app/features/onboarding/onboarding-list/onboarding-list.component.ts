// Path: GeneralWebApi/Frontend/general-frontend/src/app/features/onboarding/onboarding-list/onboarding-list.component.ts
import {
  Component,
  DestroyRef,
  computed,
  effect,
  inject,
  signal,
  untracked,
} from '@angular/core';
import { CommonModule } from '@angular/common';
import { takeUntilDestroyed, toSignal } from '@angular/core/rxjs-interop';
import { ActivatedRoute, RouterModule } from '@angular/router';
import { BehaviorSubject, Observable, Subscription } from 'rxjs';
import { filter, finalize, map, take } from 'rxjs/operators';
import {
  BaseAsyncStateComponent,
  BaseBadgeComponent,
  BaseButtonComponent,
  BasePaginationComponent,
  BasePrivatePageContainerComponent,
  BaseSearchComponent,
  BaseTabsComponent,
  PaginationConfig,
  SearchConfig,
  TabItem,
} from '../../../Shared/components/base';
import { DialogService, NotificationService } from '../../../Shared/services';
import { createTranslator } from '../../../Shared/utils/translator';
import { TranslatePipe } from '@core/pipes/translate.pipe';
import { AuthService } from '@core/services/auth.service';
import {
  Checklist,
  ChecklistItem,
  ChecklistKind,
  ChecklistService,
  NewChecklistItem,
} from '@core/services/checklist.service';
import { EmployeeService } from '@core/services/employee.service';
import { LocaleService } from '@core/services/locale.service';
import { asUtc } from '@core/utils/date.util';
import { Employee } from 'app/contracts/employees/employee.model';
import { getDaysBetween, getToday } from '../../contracts/contract-dates';
import { ChecklistItemFormComponent } from './checklist-item-form.component';

/**
 * What HR and the direct managers have to do when somebody starts or leaves.
 * The lists are created by the API; ?employeeId= shows those of one person
 */
@Component({
  selector: 'app-onboarding-list',
  standalone: true,
  imports: [
    CommonModule,
    RouterModule,
    BaseAsyncStateComponent,
    BaseBadgeComponent,
    BaseButtonComponent,
    BasePaginationComponent,
    BasePrivatePageContainerComponent,
    BaseSearchComponent,
    BaseTabsComponent,
    ChecklistItemFormComponent,
    TranslatePipe,
  ],
  templateUrl: './onboarding-list.component.html',
  styleUrls: ['./onboarding-list.component.scss'],
})
export class OnboardingListComponent {
  private checklistService = inject(ChecklistService);
  private employeeService = inject(EmployeeService);
  private dialogService = inject(DialogService);
  private notificationService = inject(NotificationService);
  private localeService = inject(LocaleService);
  private destroyRef = inject(DestroyRef);
  private loadRequest?: Subscription;
  private t = createTranslator();

  // Same rule as the API
  readonly isHr = inject(AuthService)
    .getRolesFromToken()
    .some(role => role === 'Admin' || role === 'Manager');

  employeeId = toSignal(
    inject(ActivatedRoute).queryParamMap.pipe(
      map(params => Number(params.get('employeeId')) || null)
    ),
    { initialValue: null }
  );
  /** The one of ?employeeId= */
  employee = signal<Employee | null>(null);

  checklists$ = new BehaviorSubject<Checklist[]>([]);
  loading$ = new BehaviorSubject<boolean>(false);
  error$ = new BehaviorSubject<string | null>(null);
  saving = signal(false);
  /** Checklist that gets a new item */
  extended = signal<Checklist | null>(null);

  tab = signal('open');
  searchTerm = signal('');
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

  tabs = computed<TabItem[]>(() =>
    ['open', 'completed'].map(id => ({
      id,
      label: this.t(`onboarding.tabs.${id}`),
    }))
  );
  searchConfig = computed<SearchConfig>(() => ({
    placeholder: this.t('approvals.searchPlaceholder'),
    debounceTime: 300,
    minLength: 1,
    showClearButton: true,
    showSearchButton: true,
  }));

  constructor() {
    effect(onCleanup => {
      const id = this.employeeId();
      untracked(() => {
        this.employee.set(null);
        this.extended.set(null);
        this.searchTerm.set('');
        this.onPageChange(1);
      });
      if (!id) return;
      // Without the name the lists are still useful
      const request = this.employeeService.getEmployeeById(`${id}`).subscribe({
        next: employee => this.employee.set(employee),
        error: () => this.employee.set(null),
      });
      onCleanup(() => request.unsubscribe());
    });
  }

  onTabChange(tab: string): void {
    this.tab.set(tab);
    this.onPageChange(1);
  }

  onSearch(term: string): void {
    this.searchTerm.set(term.trim());
    this.onPageChange(1);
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

  onStart(kind: ChecklistKind): void {
    this.save(this.checklistService.start(this.employeeId()!, kind), () =>
      this.tab.set('open')
    );
  }

  onToggle(checklist: Checklist, item: ChecklistItem, event: Event): void {
    const checkbox = event.target as HTMLInputElement;
    const done = checkbox.checked;
    const wasLast =
      done && this.countDone(checklist) === checklist.items.length - 1;
    this.save(
      this.checklistService.setDone(checklist.id, item.id, done),
      () => {
        if (!wasLast) return;
        // It disappears from this tab
        this.notificationService.success(
          this.t('onboarding.finished'),
          checklist.employeeName,
          { duration: 3000 }
        );
      },
      () => (checkbox.checked = !done)
    );
  }

  onAddItem(item: NewChecklistItem): void {
    this.save(this.checklistService.addItem(this.extended()!.id, item), () => {
      this.extended.set(null);
      this.tab.set('open'); // There is something to do again
    });
  }

  onDeleteItem(checklist: Checklist, item: ChecklistItem): void {
    this.confirmDelete(
      this.t('onboarding.deleteItem', { title: this.getTitle(item) }),
      this.checklistService.removeItem(checklist.id, item.id)
    );
  }

  onDelete(checklist: Checklist): void {
    this.confirmDelete(
      this.t('onboarding.deleteList', { name: checklist.employeeName }),
      this.checklistService.remove(checklist.id)
    );
  }

  countDone({ items }: Checklist): number {
    return items.filter(({ completedAt }) => completedAt).length;
  }

  getTitle({ key, title }: ChecklistItem): string {
    return key ? this.t(`onboarding.items.${key}`) : (title ?? '');
  }

  isLate({ completedAt, dueDate }: ChecklistItem): boolean {
    return !completedAt && dueDate.slice(0, 10) < getToday();
  }

  getDueText({ completedAt, completedBy, dueDate }: ChecklistItem): string {
    if (completedAt) {
      const date = this.localeService.formatDay(asUtc(completedAt));
      return completedBy
        ? this.t('onboarding.doneBy', { date, name: completedBy })
        : this.t('onboarding.done', { date });
    }
    const daysLate = getDaysBetween(dueDate, getToday());
    if (daysLate < 0) return this.localeService.formatDay(dueDate);
    if (daysLate === 0) return this.t('tasks.due.today');
    return this.t(
      daysLate === 1 ? 'tasks.due.oneDayLate' : 'tasks.due.daysLate',
      { count: daysLate }
    );
  }

  formatDay(day: string): string {
    return this.localeService.formatDay(day, 'long');
  }

  private confirmDelete(message: string, request: Observable<unknown>): void {
    this.dialogService
      .confirmDelete(message)
      .pipe(take(1), filter(Boolean))
      .subscribe(() => this.save(request));
  }

  private save(
    request: Observable<unknown>,
    done?: () => void,
    failed?: () => void
  ): void {
    this.saving.set(true);
    request.pipe(finalize(() => this.saving.set(false))).subscribe({
      next: () => {
        done?.();
        this.load(true);
      },
      error: error => {
        failed?.();
        this.notificationService.error(
          this.t('common.saveFailed'),
          error.message,
          { duration: 5000 }
        );
      },
    });
  }

  /** Quietly after a change: the page must not jump at every checkbox */
  private load(quietly = false): void {
    if (!quietly) this.loading$.next(true);
    this.error$.next(null);
    this.loadRequest?.unsubscribe();
    this.loadRequest = this.checklistService
      .search({
        completed: this.tab() === 'completed',
        employeeId: this.employeeId() ?? undefined,
        searchTerm: this.searchTerm() || undefined,
        pageNumber: this.currentPage(),
        pageSize: this.pageSize(),
      })
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: ({ items, totalCount }) => {
          this.totalItems.set(totalCount);
          // The last one of the last page is gone
          if (!items.length && this.currentPage() > this.totalPages()) {
            this.onPageChange(this.totalPages());
            return;
          }
          this.checklists$.next(items);
          this.loading$.next(false);
        },
        error: error => {
          this.error$.next(error.message || this.t('onboarding.loadFailed'));
          this.loading$.next(false);
        },
      });
  }
}
