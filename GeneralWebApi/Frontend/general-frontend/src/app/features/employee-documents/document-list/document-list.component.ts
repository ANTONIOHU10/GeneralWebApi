// Path: GeneralWebApi/Frontend/general-frontend/src/app/features/employee-documents/document-list/document-list.component.ts
import {
  Component,
  DestroyRef,
  OnInit,
  WritableSignal,
  computed,
  inject,
  input,
  signal,
} from '@angular/core';
import { CommonModule } from '@angular/common';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { FormsModule } from '@angular/forms';
import { BehaviorSubject, Subscription } from 'rxjs';
import {
  BaseAsyncStateComponent,
  BaseAvatarComponent,
  BaseBadgeComponent,
  BaseButtonComponent,
  BasePaginationComponent,
  BasePrivatePageContainerComponent,
  BaseSearchComponent,
  BaseSelectComponent,
  BaseTableComponent,
  PaginationConfig,
  SearchConfig,
  SelectOption,
  TableAction,
  TableColumn,
  TableConfig,
} from '../../../Shared/components/base';
import { DetailPanel } from '../../../Shared/utils/detail-panel';
import { getInitials } from '../../../Shared/utils/initials';
import { createTranslator } from '../../../Shared/utils/translator';
import { TranslatePipe } from '@core/pipes/translate.pipe';
import { AuthService } from '@core/services/auth.service';
import { EmployeeDocumentService } from '@core/services/employee-document.service';
import { LocaleService } from '@core/services/locale.service';
import {
  EmployeeDocument,
  IDENTITY_DOCUMENT_TYPES,
} from 'app/contracts/employee-documents/employee-document.model';
import { DocumentDetailComponent } from '../document-detail/document-detail.component';
import { getEmployeeName, getFieldLabel } from '../document-fields';
import { DocumentFormComponent } from '../document-form/document-form.component';
import {
  DocumentKind,
  getTypeLabelKey,
  getValidity,
  getValidityFilter,
} from '../document-kinds';

/**
 * Page of one kind of employee documents: the list, and the form to add one
 */
@Component({
  selector: 'app-document-list',
  standalone: true,
  imports: [
    CommonModule,
    FormsModule,
    BaseAsyncStateComponent,
    BaseAvatarComponent,
    BaseBadgeComponent,
    BaseButtonComponent,
    BasePaginationComponent,
    BasePrivatePageContainerComponent,
    BaseSearchComponent,
    BaseSelectComponent,
    BaseTableComponent,
    DocumentDetailComponent,
    DocumentFormComponent,
    TranslatePipe,
  ],
  templateUrl: './document-list.component.html',
  styleUrls: ['./document-list.component.scss'],
})
export class DocumentListComponent implements OnInit {
  private documentService = inject(EmployeeDocumentService);
  private localeService = inject(LocaleService);
  private destroyRef = inject(DestroyRef);
  private loadRequest?: Subscription;
  readonly t = createTranslator();

  readonly getInitials = getInitials;
  readonly getEmployeeName = getEmployeeName;

  kind = input.required<DocumentKind>();

  documents$ = new BehaviorSubject<EmployeeDocument[]>([]);
  loading$ = new BehaviorSubject<boolean>(false);
  error$ = new BehaviorSubject<string | null>(null);

  activeTab = signal<'list' | 'add'>('list');
  // From the URL (?documentId=5), so links and the back button work
  readonly panel = new DetailPanel('documentId');
  // Same rule as the API
  readonly canEdit = inject(AuthService)
    .getRolesFromToken()
    .some(role => role === 'Admin' || role === 'Manager');

  // Filters
  searchTerm = signal('');
  type = signal('');
  validity = signal('');

  // Sorting and pagination, done by the API
  sortColumn = signal('');
  sortDirection = signal<'asc' | 'desc'>('asc');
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

  searchConfig = computed<SearchConfig>(() => ({
    placeholder: this.text('searchPlaceholder'),
    debounceTime: 300,
    minLength: 1,
    showClearButton: true,
    showSearchButton: true,
  }));
  typeOptions = computed<SelectOption[]>(() => [
    { value: '', label: this.t('employeeDocuments.allTypes') },
    ...IDENTITY_DOCUMENT_TYPES.map(value => ({
      value,
      label: this.t(getTypeLabelKey(value)),
    })),
  ]);
  validityOptions = computed<SelectOption[]>(() => [
    { value: '', label: this.t('employeeDocuments.anyValidity') },
    ...['soon', 'expired'].map(value => ({
      value,
      label: this.t(`employeeDocuments.validity.${value}`),
    })),
  ]);

  tableColumns = computed<TableColumn[]>(() => {
    const { columns, expiry } = this.kind();
    return [
      {
        key: 'employeeName',
        label: this.t('employeeDocuments.employee'),
        width: '24%',
        type: 'custom',
        templateKey: 'name', // Matches ContentChild reference name
        sortable: true,
      },
      {
        key: columns.title,
        label: getFieldLabel(this.t, columns.title),
        width: expiry ? '22%' : '26%',
        type: 'custom',
        templateKey: 'type',
        sortable: true,
      },
      {
        key: columns.issuer,
        label: getFieldLabel(this.t, columns.issuer),
        width: expiry ? '23%' : '25%',
        type: 'custom',
        templateKey: 'level', // The table only knows some template names
        sortable: true,
      },
      {
        key: columns.date,
        label: expiry
          ? getFieldLabel(this.t, columns.date)
          : this.t('employeeDocuments.period'),
        width: expiry ? '16%' : '25%',
        type: 'custom',
        templateKey: 'date',
        sortable: true,
      },
      ...(expiry
        ? [
            {
              key: 'validity',
              label: this.t('common.status'),
              width: '15%',
              type: 'custom' as const,
              templateKey: 'status',
            },
          ]
        : []),
    ];
  });
  tableActions = computed<TableAction[]>(() => [
    {
      label: this.t('table.actions.view'),
      icon: 'visibility',
      onClick: item => this.open(item),
    },
    {
      label: this.t('table.actions.edit'),
      icon: 'edit',
      onClick: item => this.open(item, true),
      visible: () => this.canEdit,
    },
  ]);
  readonly tableConfig: TableConfig = {
    showHeader: true,
    showFooter: false, // The page has its own pagination
    showPagination: false,
    showSearch: false, // The filter bar has the search
    showActions: true,
    striped: true,
    hoverable: true,
    serverSidePagination: true,
    actionsMenu: true,
  };

  ngOnInit(): void {
    const { column, descending } = this.kind().sort;
    this.sortColumn.set(column);
    this.sortDirection.set(descending ? 'desc' : 'asc');
    this.load();
  }

  /** Text that differs between the kinds */
  text(key: string): string {
    return this.t(`employeeDocuments.${this.kind().key}.${key}`);
  }

  getValidity(document: EmployeeDocument) {
    return getValidity(this.kind(), document);
  }

  formatDate(document: EmployeeDocument): string {
    return this.kind().formatDate(
      document,
      day => this.localeService.formatDay(day),
      this.t
    );
  }

  open(item: unknown, edit = false): void {
    this.panel.open((item as EmployeeDocument).id, edit);
  }

  filterBy(filter: WritableSignal<string>, value: string): void {
    filter.set(value ?? '');
    this.loadFirstPage();
  }

  onSort(event: { column: string; direction: 'asc' | 'desc' }): void {
    this.sortColumn.set(event.column);
    this.sortDirection.set(event.direction);
    this.loadFirstPage();
  }

  onPageChange(page: number): void {
    this.currentPage.set(page);
    this.load();
  }

  onPageSizeChange(pageSize: number): void {
    this.pageSize.set(pageSize);
    this.loadFirstPage();
  }

  onCreated(): void {
    this.activeTab.set('list');
    this.loadFirstPage();
  }

  onRetryLoad = () => this.load();

  load(): void {
    this.loading$.next(true);
    this.error$.next(null);
    this.loadRequest?.unsubscribe(); // Only the latest filters count
    this.loadRequest = this.documentService
      .search(this.kind().endpoint, {
        searchTerm: this.searchTerm().trim() || undefined,
        documentType: this.type() || undefined,
        ...getValidityFilter(this.kind(), this.validity()),
        sortBy: this.sortColumn(),
        sortDescending: this.sortDirection() === 'desc',
        pageNumber: this.currentPage(),
        pageSize: this.pageSize(),
      })
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: ({ items, totalCount }) => {
          this.totalItems.set(totalCount);
          // The last row of the last page was deleted
          if (!items.length && this.currentPage() > 1) {
            this.onPageChange(this.totalPages());
            return;
          }
          this.documents$.next(items);
          this.loading$.next(false);
        },
        error: error => {
          this.error$.next(error.message || 'Failed to load documents');
          this.loading$.next(false);
        },
      });
  }

  private loadFirstPage(): void {
    this.currentPage.set(1);
    this.load();
  }
}
