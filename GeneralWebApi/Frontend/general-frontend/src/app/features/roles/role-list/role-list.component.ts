// Path: GeneralWebApi/Frontend/general-frontend/src/app/features/roles/role-list/role-list.component.ts
import { Component, OnInit, OnDestroy, inject, signal } from '@angular/core';
import { CommonModule } from '@angular/common';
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
  BaseButtonComponent,
  BasePaginationComponent,
  BaseSearchComponent,
  PaginationConfig,
  SearchConfig,
  TableColumn,
  TableAction,
  TableConfig,
} from '../../../Shared/components/base';
import { DetailPanel } from '../../../Shared/utils/detail-panel';
import { LocalList } from '../../../Shared/utils/local-list';
import { TranslatePipe } from '@core/pipes/translate.pipe';
import { TranslationService } from '@core/services/translation.service';
import { NotificationService, DialogService } from '../../../Shared/services';
import { RoleDetailComponent } from '../role-detail/role-detail.component';
import { AddRoleComponent } from '../add-role/add-role.component';
import { AuthService } from '@core/services/auth.service';
import { RoleService, RoleList } from '@core/services/role.service';

@Component({
  selector: 'app-role-list',
  standalone: true,
  imports: [
    CommonModule,
    BasePrivatePageContainerComponent,
    BaseAsyncStateComponent,
    BaseTableComponent,
    BaseButtonComponent,
    BasePaginationComponent,
    BaseSearchComponent,
    RoleDetailComponent,
    AddRoleComponent,
    TranslatePipe,
  ],
  templateUrl: './role-list.component.html',
  styleUrls: ['./role-list.component.scss'],
})
export class RoleListComponent implements OnInit, OnDestroy {
  private notificationService = inject(NotificationService);
  private dialogService = inject(DialogService);
  private roleService = inject(RoleService);
  private translationService = inject(TranslationService);
  private destroy$ = new Subject<void>();

  // All roles are loaded at once
  list = new LocalList<RoleList>(
    role => `${role.name} ${role.description ?? ''}`
  );
  page$ = toObservable(this.list.page);
  loading$ = new BehaviorSubject<boolean>(false);
  error$ = new BehaviorSubject<string | null>(null);

  activeTab = signal<'list' | 'add'>('list');
  searchConfig: SearchConfig = {};
  paginationConfig: PaginationConfig = {
    compact: true,
    pageSizeOptions: [10, 20, 50],
  };

  // From the URL (?roleId=5), so links and the back button work
  readonly panel = new DetailPanel('roleId');
  // Same rule as the API
  readonly canEdit = inject(AuthService).getRolesFromToken().includes('Admin');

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

    this.loadRoles();
  }

  ngOnDestroy(): void {
    this.destroy$.next();
    this.destroy$.complete();
  }

  /**
   * Initialize the search with translations
   */
  private initializeTexts(): void {
    const t = (key: string) => this.translationService.translate(key);
    this.searchConfig = {
      placeholder: t('roles.searchPlaceholder'),
      debounceTime: 300,
      minLength: 1,
      showClearButton: true,
      showSearchButton: true,
    };
  }

  /**
   * Initialize table columns and actions with translations
   */
  private initializeTable(): void {
    this.tableColumns = [
      {
        key: 'name',
        label: this.translationService.translate('roles.columns.name'),
        width: '44%',
        type: 'custom',
        templateKey: 'name', // Matches ContentChild reference name
        sortable: true,
      },
      {
        key: 'permissionCount',
        label: this.translationService.translate('roles.columns.permissions'),
        width: '18%',
        type: 'number',
        align: 'right',
        sortable: true,
      },
      {
        key: 'employeeCount',
        label: this.translationService.translate('roles.columns.users'),
        width: '18%',
        type: 'number',
        align: 'right',
        sortable: true,
      },
      {
        key: 'createdAt',
        label: this.translationService.translate('roles.columns.createdAt'),
        width: '20%',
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
        onClick: item => this.onView(item as RoleList),
      },
      {
        label: this.translationService.translate('table.actions.edit'),
        icon: 'edit',
        variant: 'ghost',
        showLabel: false,
        onClick: item => this.onEdit(item as RoleList),
        visible: () => this.canEdit,
      },
      {
        label: this.translationService.translate('table.actions.delete'),
        icon: 'delete',
        variant: 'danger',
        showLabel: false,
        onClick: item => this.onDelete(item as RoleList),
        visible: () => this.canEdit,
      },
    ];
  }

  loadRoles(): void {
    this.loading$.next(true);
    this.error$.next(null);
    this.roleService
      .getRoles()
      .pipe(
        first(),
        catchError(err => {
          const message = err.message || 'Failed to load roles';
          this.error$.next(message);
          this.notificationService.error('Load Failed', message, {
            duration: 5000,
          });
          return of([] as RoleList[]);
        })
      )
      .subscribe(roles => {
        this.list.all.set(roles);
        this.loading$.next(false);
      });
  }

  onView(role: RoleList): void {
    this.panel.open(role.id);
  }

  onEdit(role: RoleList): void {
    this.panel.open(role.id, true);
  }

  onDelete(role: Pick<RoleList, 'id' | 'name'>): void {
    this.dialogService
      .confirm({
        title: this.translationService.translate('common.deleteConfirm.title'),
        message: this.translationService.translate(
          'roles.delete.confirmMessage',
          { name: role.name }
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
        this.roleService
          .deleteRole(role.id)
          .pipe(
            first(),
            catchError(err => {
              this.notificationService.error(
                this.translationService.translate('common.deleteFailed'),
                err.message || role.name,
                { duration: 5000 }
              );
              return of(false);
            })
          )
          .subscribe(success => {
            if (success) {
              this.panel.close();
              this.list.all.update(roles =>
                roles.filter(r => r.id !== role.id)
              );
              this.notificationService.success(
                this.translationService.translate('common.deleted'),
                role.name,
                { duration: 3000 }
              );
            }
          });
      });
  }

  onRoleCreated(): void {
    this.loadRoles();
    this.activeTab.set('list');
  }

  onRowClick = (item: unknown) => this.onView(item as RoleList);
  onRetryLoad = () => this.loadRoles();
}
