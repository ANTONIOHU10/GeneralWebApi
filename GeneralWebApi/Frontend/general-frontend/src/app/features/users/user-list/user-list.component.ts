// Path: GeneralWebApi/Frontend/general-frontend/src/app/features/users/user-list/user-list.component.ts
import { Component, OnInit, OnDestroy, inject, signal } from '@angular/core';
import { CommonModule } from '@angular/common';
import { FormsModule } from '@angular/forms';
import { toObservable } from '@angular/core/rxjs-interop';
import { BehaviorSubject, of, Subject } from 'rxjs';
import {
  first,
  catchError,
  filter,
  distinctUntilChanged,
  takeUntil,
} from 'rxjs/operators';
import {
  BasePrivatePageContainerComponent,
  BaseAsyncStateComponent,
  BaseTableComponent,
  BaseAvatarComponent,
  BaseBadgeComponent,
  BaseButtonComponent,
  BasePaginationComponent,
  BaseSearchComponent,
  BaseSelectComponent,
  PaginationConfig,
  SearchConfig,
  SelectOption,
  TableColumn,
  TableAction,
  TableConfig,
} from '../../../Shared/components/base';
import { DetailPanel } from '../../../Shared/utils/detail-panel';
import { LocalList } from '../../../Shared/utils/local-list';
import { getInitials } from '../../../Shared/utils/initials';
import { TranslatePipe } from '@core/pipes/translate.pipe';
import { TranslationService } from '@core/services/translation.service';
import { NotificationService, DialogService } from '../../../Shared/services';
import { AuthService } from '@core/services/auth.service';
import { UserDetailComponent } from '../user-detail/user-detail.component';
import { AddUserComponent } from '../add-user/add-user.component';
import { UserService, UserWithEmployee } from '@core/services/user.service';
import { USER_ROLES } from '../user-form';

type UserRow = UserWithEmployee & { fullName: string };

@Component({
  selector: 'app-user-list',
  standalone: true,
  imports: [
    CommonModule,
    FormsModule,
    BasePrivatePageContainerComponent,
    BaseAsyncStateComponent,
    BaseTableComponent,
    BaseAvatarComponent,
    BaseBadgeComponent,
    BaseButtonComponent,
    BasePaginationComponent,
    BaseSearchComponent,
    BaseSelectComponent,
    UserDetailComponent,
    AddUserComponent,
    TranslatePipe,
  ],
  templateUrl: './user-list.component.html',
  styleUrls: ['./user-list.component.scss'],
})
export class UserListComponent implements OnInit, OnDestroy {
  private notificationService = inject(NotificationService);
  private dialogService = inject(DialogService);
  private userService = inject(UserService);
  private translationService = inject(TranslationService);
  private destroy$ = new Subject<void>();

  // The backend returns all users at once
  role = signal('');
  list = new LocalList<UserRow>(
    user => `${user.fullName} ${user.username} ${user.email}`,
    user => !this.role() || user.role === this.role()
  );
  page$ = toObservable(this.list.page);
  loading$ = new BehaviorSubject<boolean>(false);
  error$ = new BehaviorSubject<string | null>(null);

  activeTab = signal<'list' | 'add'>('list');
  searchConfig: SearchConfig = {};
  roleOptions: SelectOption[] = [];
  paginationConfig: PaginationConfig = {
    compact: true,
    pageSizeOptions: [10, 20, 50],
  };

  readonly getInitials = getInitials;

  // From the URL (?userId=5), so links and the back button work
  readonly panel = new DetailPanel('userId');
  private authService = inject(AuthService);
  private isAdmin = this.authService.getRolesFromToken().includes('Admin');
  private ownId = this.authService.getUserFromToken()?.id;

  tableColumns: TableColumn[] = [];
  tableActions: TableAction[] = [];
  tableConfig: TableConfig = {
    showHeader: true,
    showFooter: false, // The page has its own pagination
    showPagination: false,
    showSearch: false, // The filter bar has the search
    showActions: true,
    striped: true,
    hoverable: true,
    bordered: false,
    size: 'medium',
    loading: false,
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

    this.loadUsers();
  }

  ngOnDestroy(): void {
    this.destroy$.next();
    this.destroy$.complete();
  }

  /**
   * Initialize the search and filter with translations
   */
  private initializeTexts(): void {
    const t = (key: string) => this.translationService.translate(key);
    this.searchConfig = {
      placeholder: t('users.searchPlaceholder'),
      debounceTime: 300,
      minLength: 1,
      showClearButton: true,
      showSearchButton: true,
    };
    this.roleOptions = [
      { value: '', label: t('users.filters.allRoles') },
      ...USER_ROLES.map(role => ({
        value: role,
        label: t(`employees.detail.options.role.${role.toLowerCase()}`),
      })),
    ];
  }

  /**
   * Initialize table columns and actions with translations
   */
  private initializeTable(): void {
    this.tableColumns = [
      {
        key: 'fullName',
        label: this.translationService.translate('users.columns.user'),
        width: '32%',
        type: 'custom',
        templateKey: 'name', // Matches ContentChild reference name
        sortable: true,
      },
      {
        key: 'username',
        label: this.translationService.translate('users.columns.username'),
        width: '18%',
        type: 'text',
        sortable: true,
      },
      {
        key: 'role',
        label: this.translationService.translate('users.columns.role'),
        width: '14%',
        type: 'custom',
        templateKey: 'type', // Matches ContentChild reference name
        sortable: false,
      },
      {
        key: 'departmentName',
        label: this.translationService.translate('users.columns.department'),
        width: '20%',
        type: 'text',
        sortable: true,
      },
      {
        key: 'createdAt',
        label: this.translationService.translate('users.columns.createdAt'),
        width: '16%',
        type: 'date',
        sortable: true,
      },
    ];

    this.tableActions = [
      {
        label: this.translationService.translate('table.actions.view'),
        icon: 'visibility',
        variant: 'ghost',
        showLabel: false,
        onClick: item => this.onView(item as UserRow),
      },
      {
        label: this.translationService.translate('table.actions.edit'),
        icon: 'edit',
        variant: 'ghost',
        showLabel: false,
        onClick: item => this.onEdit(item as UserRow),
        visible: item => this.mayEdit(item as UserRow),
      },
      {
        label: this.translationService.translate('table.actions.delete'),
        icon: 'delete',
        variant: 'danger',
        showLabel: false,
        onClick: item => this.onDelete(item as UserRow),
        visible: () => this.isAdmin,
      },
    ];
  }

  loadUsers(): void {
    this.loading$.next(true);
    this.error$.next(null);
    this.userService
      .getUsersWithEmployee()
      .pipe(
        first(),
        catchError(err => {
          const message = err.message || 'Failed to load users';
          this.error$.next(message);
          this.notificationService.error('Load Failed', message, {
            duration: 5000,
          });
          return of([] as UserWithEmployee[]);
        })
      )
      .subscribe(users => {
        this.list.all.set(
          users.map(user => ({
            ...user,
            fullName: user.employeeName || user.username,
          }))
        );
        this.loading$.next(false);
      });
  }

  onRoleFilterChange(role: string): void {
    this.role.set(role);
    this.list.goToPage(1);
  }

  /** Same rule as the API: a manager edits only users and the own account */
  private mayEdit(user: UserWithEmployee): boolean {
    return (
      this.isAdmin || user.role === 'User' || String(user.userId) === this.ownId
    );
  }

  onView(user: UserRow): void {
    this.panel.open(user.userId);
  }

  onEdit(user: UserRow): void {
    this.panel.open(user.userId, true);
  }

  onDelete(user: UserWithEmployee): void {
    this.dialogService
      .confirm({
        title: this.translationService.translate('common.deleteConfirm.title'),
        message: this.translationService.translate(
          'users.delete.confirmMessage',
          { name: user.username }
        ),
        confirmText: this.translationService.translate('common.delete'),
        cancelText: this.translationService.translate('common.cancel'),
        confirmVariant: 'danger',
        icon: 'warning',
      })
      .pipe(
        first(),
        filter(c => c)
      )
      .subscribe(() => {
        this.userService
          .deleteUser(user.userId)
          .pipe(
            first(),
            catchError(err => {
              this.notificationService.error(
                this.translationService.translate('common.deleteFailed'),
                err.message || user.username,
                { duration: 5000 }
              );
              return of(false);
            })
          )
          .subscribe(success => {
            if (success) {
              this.panel.close();
              this.list.all.update(users =>
                users.filter(u => u.userId !== user.userId)
              );
              this.notificationService.success(
                this.translationService.translate('common.deleted'),
                user.username,
                { duration: 3000 }
              );
            }
          });
      });
  }

  onUserCreated(): void {
    this.loadUsers();
    this.activeTab.set('list');
  }

  onRowClick = (item: unknown) => this.onView(item as UserRow);
  onRetryLoad = () => this.loadUsers();
}
