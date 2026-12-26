// Path: GeneralWebApi/Frontend/general-frontend/src/app/features/permissions/permission-list/permission-list.component.ts
import {
  Component,
  OnInit,
  OnDestroy,
  inject,
  signal,
  computed,
} from '@angular/core';
import { CommonModule } from '@angular/common';
import { FormsModule } from '@angular/forms';
import { toObservable } from '@angular/core/rxjs-interop';
import { BehaviorSubject, of, Subject } from 'rxjs';
import {
  first,
  catchError,
  takeUntil,
  distinctUntilChanged,
  filter,
} from 'rxjs/operators';
import {
  BasePrivatePageContainerComponent,
  BaseAsyncStateComponent,
  BaseTableComponent,
  BaseButtonComponent,
  BaseSearchComponent,
  BaseSelectComponent,
  SearchConfig,
  SelectOption,
  TableColumn,
  TableConfig,
} from '../../../Shared/components/base';
import { LocalList } from '../../../Shared/utils/local-list';
import { NotificationService } from '../../../Shared/services';
import { TranslationService } from '@core/services/translation.service';
import { TranslatePipe } from '@core/pipes/translate.pipe';
import {
  PermissionService,
  PermissionList as BackendPermissionList,
} from '../../../core/services/permission.service';
import { AddPermissionComponent } from '../add-permission/add-permission.component';

interface PermissionRow {
  id: number;
  name: string;
  description: string;
  module: string; // Same for "Employee" and "Employees"
  moduleLabel: string;
  action: string;
  actionLabel: string;
  roleCount: number;
}

// Titles of the modules that have a page
const MODULE_TITLES: Record<string, string> = {
  employee: 'employees.title',
  department: 'departments.title',
  position: 'positions.title',
  contract: 'contracts.title',
  user: 'users.title',
  role: 'roles.title',
  permission: 'permissions.title',
  system: 'permissions.type.system',
};

const ACTIONS = [
  'create',
  'read',
  'update',
  'delete',
  'assign',
  'approve',
  'export',
  'admin',
  'config',
  'audit',
  'manage',
];

@Component({
  selector: 'app-permission-list',
  standalone: true,
  imports: [
    CommonModule,
    FormsModule,
    BasePrivatePageContainerComponent,
    BaseAsyncStateComponent,
    BaseTableComponent,
    BaseButtonComponent,
    BaseSearchComponent,
    BaseSelectComponent,
    AddPermissionComponent,
    TranslatePipe,
  ],
  templateUrl: './permission-list.component.html',
  styleUrls: ['./permission-list.component.scss'],
})
export class PermissionListComponent implements OnInit, OnDestroy {
  private notificationService = inject(NotificationService);
  private permissionService = inject(PermissionService);
  private translationService = inject(TranslationService);
  private destroy$ = new Subject<void>();

  // All permissions are loaded at once and shown without pages
  module = signal('');
  action = signal('');
  list = new LocalList<PermissionRow>(
    permission =>
      `${permission.name} ${permission.description} ${permission.moduleLabel}`,
    permission =>
      (!this.module() || permission.module === this.module()) &&
      (!this.action() || permission.action === this.action())
  );
  page$ = toObservable(this.list.filtered);
  loading$ = new BehaviorSubject<boolean>(false);
  error$ = new BehaviorSubject<string | null>(null);

  // Permissions of each module, by the name of the module
  groups = computed(() => {
    const groups = new Map<string, PermissionRow[]>();
    for (const permission of this.list.filtered()) {
      const label = permission.moduleLabel;
      groups.set(label, [...(groups.get(label) ?? []), permission]);
    }
    return [...groups]
      .map(([label, permissions]) => ({ label, permissions }))
      .sort((a, b) => a.label.localeCompare(b.label));
  });

  activeTab = signal<'list' | 'add'>('list');
  searchConfig: SearchConfig = {};
  moduleOptions = signal<SelectOption[]>([]);
  actionOptions = signal<SelectOption[]>([]);

  tableColumns: TableColumn[] = [];
  tableConfig: TableConfig = {
    showHeader: true,
    showFooter: false,
    showPagination: false,
    showSearch: false, // The filter bar has the search
    showActions: false,
    striped: true,
    hoverable: true,
    serverSidePagination: true, // Show all rows
  };

  private permissions: BackendPermissionList[] = [];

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
        this.updateRows();
      });

    this.loadPermissions();
  }

  ngOnDestroy(): void {
    this.destroy$.next();
    this.destroy$.complete();
  }

  /**
   * Initialize the search and table columns with translations
   */
  private initializeTexts(): void {
    const t = (key: string) => this.translationService.translate(key);
    this.searchConfig = {
      placeholder: t('permissions.searchPlaceholder'),
      debounceTime: 300,
      minLength: 1,
      showClearButton: true,
      showSearchButton: true,
    };

    this.tableColumns = [
      {
        key: 'name',
        label: this.translationService.translate('permissions.columns.name'),
        width: '28%',
        type: 'code',
        sortable: true,
      },
      {
        key: 'description',
        label: this.translationService.translate(
          'permissions.columns.description'
        ),
        width: '42%',
        type: 'text',
        muted: true,
        sortable: false,
      },
      {
        key: 'actionLabel',
        label: this.translationService.translate(
          'permissions.columns.category'
        ),
        width: '16%',
        type: 'text',
        sortable: true,
      },
      {
        key: 'roleCount',
        label: this.translationService.translate('permissions.columns.roles'),
        width: '14%',
        align: 'right',
        type: 'number',
        sortable: true,
      },
    ];
  }

  /**
   * Translate the loaded permissions and collect the filter options
   */
  private updateRows(): void {
    const t = (key: string) => this.translationService.translate(key);
    const rows = this.permissions.map(permission => {
      const resource = permission.resource || permission.name.split('.')[0];
      const module = resource.toLowerCase().replace(/s$/, '');
      const action = permission.action?.toLowerCase() ?? '';
      return {
        id: permission.id,
        name: permission.name,
        description: permission.description,
        module,
        moduleLabel: MODULE_TITLES[module]
          ? t(MODULE_TITLES[module])
          : resource,
        action,
        actionLabel: ACTIONS.includes(action)
          ? t(`permissions.actions.${action}`)
          : permission.action,
        roleCount: permission.roleCount || 0,
      };
    });
    this.list.all.set(rows);

    const options = (allKey: string, entries: [string, string][]) => [
      { value: '', label: t(allKey) },
      ...[...new Map(entries)]
        .filter(([value]) => value)
        .map(([value, label]) => ({ value, label }))
        .sort((a, b) => a.label.localeCompare(b.label)),
    ];
    this.moduleOptions.set(
      options(
        'permissions.filters.allModules',
        rows.map(row => [row.module, row.moduleLabel])
      )
    );
    this.actionOptions.set(
      options(
        'permissions.filters.allCategories',
        rows.map(row => [row.action, row.actionLabel])
      )
    );
  }

  loadPermissions(): void {
    this.loading$.next(true);
    this.error$.next(null);
    this.permissionService
      .getPermissions()
      .pipe(
        first(),
        catchError(err => {
          const message =
            err.message ||
            this.translationService.translate('permissions.loadingFailed');
          this.error$.next(message);
          this.notificationService.error(
            this.translationService.translate('common.error'),
            message,
            { duration: 5000 }
          );
          return of([] as BackendPermissionList[]);
        })
      )
      .subscribe((permissions: BackendPermissionList[]) => {
        this.permissions = permissions;
        this.updateRows();
        this.loading$.next(false);
      });
  }

  onRetryLoad = () => this.loadPermissions();

  onPermissionCreated(): void {
    this.loadPermissions();
    this.activeTab.set('list');
  }
}
