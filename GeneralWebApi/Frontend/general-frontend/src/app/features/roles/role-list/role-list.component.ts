// Path: GeneralWebApi/Frontend/general-frontend/src/app/features/roles/role-list/role-list.component.ts
import { Component, OnInit, OnDestroy, inject, signal } from '@angular/core';
import { CommonModule } from '@angular/common';
import { toObservable } from '@angular/core/rxjs-interop';
import { BehaviorSubject, Subject } from 'rxjs';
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
import { LocalList } from '../../../Shared/utils/local-list';
import { TranslatePipe } from '@core/pipes/translate.pipe';
import { TranslationService } from '@core/services/translation.service';
import { NotificationService, DialogService } from '../../../Shared/services';
import { Role } from '../../../roles/role.model';
import { RoleDetailComponent } from '../role-detail/role-detail.component';
import { AddRoleComponent } from '../add-role/add-role.component';
import {
  RoleService,
  RoleList as BackendRoleList,
} from '../../../core/services/role.service';
import { of } from 'rxjs';

type RoleRow = Role & { permissionCount: number };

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
  list = new LocalList<RoleRow>(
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

  selectedRole: Role | null = null;
  isDetailModalOpen = false;
  detailMode: 'edit' | 'view' = 'view';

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
        key: 'userCount',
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
        onClick: item => this.onView(item as Role),
      },
      {
        label: this.translationService.translate('table.actions.edit'),
        icon: 'edit',
        variant: 'ghost',
        showLabel: false,
        onClick: item => this.onEdit(item as Role),
        visible: item => !(item as Role).isSystemRole,
      },
      {
        label: this.translationService.translate('table.actions.delete'),
        icon: 'delete',
        variant: 'danger',
        showLabel: false,
        onClick: item => this.onDelete(item as Role),
        visible: item => !(item as Role).isSystemRole,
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
          return of([] as BackendRoleList[]);
        })
      )
      .subscribe((backendRoles: BackendRoleList[]) => {
        // Transform backend roles to frontend Role format
        this.list.all.set(
          backendRoles.map(role => ({
            id: role.id.toString(),
            name: role.name,
            normalizedName: role.name.toUpperCase(),
            description: role.description || null,
            permissions: [], // Loaded by the detail window
            permissionCount: role.permissionCount,
            userCount: role.employeeCount,
            isSystemRole: false, // Backend doesn't have this field, default to false
            createdAt: role.createdAt,
            updatedAt: null,
          }))
        );
        this.loading$.next(false);
      });
  }

  onView(role: Role): void {
    this.selectedRole = role;
    this.detailMode = 'view';
    this.isDetailModalOpen = true;
  }

  onEdit(role: Role): void {
    this.selectedRole = role;
    this.detailMode = 'edit';
    this.isDetailModalOpen = true;
  }

  onDelete(role: Role): void {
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
        const roleId = parseInt(role.id, 10);
        this.roleService
          .deleteRole(roleId)
          .pipe(
            first(),
            catchError(err => {
              this.notificationService.error(
                'Delete Failed',
                err.message || 'Failed to delete role',
                { duration: 5000 }
              );
              return of(false);
            })
          )
          .subscribe(success => {
            if (success) {
              this.list.all.update(roles =>
                roles.filter(r => r.id !== role.id)
              );
              this.notificationService.success(
                'Deleted',
                `Role "${role.name}" has been deleted`,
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

  onRoleUpdated(): void {
    this.loadRoles();
    this.isDetailModalOpen = false;
    this.selectedRole = null;
  }

  onRowClick = (item: unknown) => this.onView(item as Role);
  onRetryLoad = () => this.loadRoles();
  onCloseDetailModal = () => {
    this.isDetailModalOpen = false;
    this.selectedRole = null;
  };
}
