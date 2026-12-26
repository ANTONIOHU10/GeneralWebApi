// Path: GeneralWebApi/Frontend/general-frontend/src/app/features/contract-templates/contract-template-list/contract-template-list.component.ts
import {
  Component,
  OnDestroy,
  OnInit,
  WritableSignal,
  inject,
  signal,
} from '@angular/core';
import { CommonModule } from '@angular/common';
import { FormsModule } from '@angular/forms';
import { BehaviorSubject, Subject, Subscription } from 'rxjs';
import { distinctUntilChanged, filter, takeUntil } from 'rxjs/operators';
import {
  BaseAsyncStateComponent,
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
import { AuthService } from '@core/services/auth.service';
import { ContractTemplateService } from '@core/services/contract-template.service';
import { TranslationService } from '@core/services/translation.service';
import { TranslatePipe } from '@core/pipes/translate.pipe';
import { ContractTemplate } from 'app/contracts/contract-templates/contract-template.model';
import { CONTRACT_TYPES } from 'app/contracts/contracts/contract.model';
import { getContractTypeLabelKey } from '../../contracts/contract-status';
import { AddContractTemplateComponent } from '../add-contract-template/add-contract-template.component';
import { ContractTemplateDetailComponent } from '../contract-template-detail/contract-template-detail.component';
import { getCategoryLabelKey } from '../template-form';

@Component({
  selector: 'app-contract-template-list',
  standalone: true,
  imports: [
    CommonModule,
    FormsModule,
    AddContractTemplateComponent,
    BaseAsyncStateComponent,
    BaseBadgeComponent,
    BaseButtonComponent,
    BasePaginationComponent,
    BasePrivatePageContainerComponent,
    BaseSearchComponent,
    BaseSelectComponent,
    BaseTableComponent,
    ContractTemplateDetailComponent,
    TranslatePipe,
  ],
  templateUrl: './contract-template-list.component.html',
  styleUrls: ['./contract-template-list.component.scss'],
})
export class ContractTemplateListComponent implements OnInit, OnDestroy {
  private templateService = inject(ContractTemplateService);
  private translationService = inject(TranslationService);
  private destroy$ = new Subject<void>();
  private loadRequest?: Subscription;

  templates$ = new BehaviorSubject<ContractTemplate[]>([]);
  loading$ = new BehaviorSubject<boolean>(false);
  error$ = new BehaviorSubject<string | null>(null);

  activeTab = signal<'list' | 'add'>('list');
  // From the URL (?templateId=5), so links and the back button work
  readonly panel = new DetailPanel('templateId');
  // Same rule as the API
  readonly canEdit = inject(AuthService)
    .getRolesFromToken()
    .some(role => role === 'Admin' || role === 'Manager');

  // Filters
  searchTerm = signal('');
  contractType = signal('');
  status = signal('');
  searchConfig: SearchConfig = {};
  typeOptions: SelectOption[] = [];
  statusOptions: SelectOption[] = [];

  // Sorting and pagination, done by the API
  sortBy = signal('name');
  sortDescending = signal(false);
  totalItems = signal(0);
  totalPages = signal(1);
  currentPage = signal(1);
  pageSize = signal(10);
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
    showSearch: false, // The filter bar has the search
    showActions: true,
    striped: true,
    hoverable: true,
    serverSidePagination: true,
    actionsMenu: true,
  };

  readonly getTypeLabelKey = getContractTypeLabelKey;
  readonly getCategoryLabelKey = getCategoryLabelKey;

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

    this.loadTemplates();
  }

  ngOnDestroy(): void {
    this.destroy$.next();
    this.destroy$.complete();
  }

  private initializeTexts(): void {
    const t = (key: string) => this.translationService.translate(key);
    this.searchConfig = {
      placeholder: t('contractTemplates.searchPlaceholder'),
      debounceTime: 300,
      minLength: 1,
      showClearButton: true,
      showSearchButton: true,
    };
    this.typeOptions = [
      { value: '', label: t('contracts.filters.allTypes') },
      ...CONTRACT_TYPES.map(({ value }) => ({
        value,
        label: t(getContractTypeLabelKey(value)),
      })),
    ];
    this.statusOptions = [
      { value: '', label: t('contracts.filters.anyStatus') },
      { value: 'active', label: t('contractTemplates.status.active') },
      { value: 'inactive', label: t('contractTemplates.status.inactive') },
    ];
  }

  private initializeTable(): void {
    const t = (key: string) => this.translationService.translate(key);
    this.tableColumns = [
      {
        key: 'name',
        label: t('common.name'),
        width: '37%',
        type: 'custom',
        templateKey: 'name', // Matches ContentChild reference name
        sortable: true,
      },
      {
        key: 'contractType',
        label: t('common.type'),
        width: '17%',
        type: 'custom',
        templateKey: 'type',
        sortable: true,
      },
      {
        key: 'category',
        label: t('contractTemplates.columns.category'),
        width: '16%',
        type: 'custom',
        templateKey: 'level', // The table only knows some template names
        sortable: true,
      },
      {
        key: 'isActive',
        label: t('common.status'),
        width: '14%',
        type: 'custom',
        templateKey: 'status',
        sortable: true,
      },
      {
        key: 'usageCount',
        label: t('contractTemplates.columns.usageCount'),
        width: '16%',
        align: 'right',
        type: 'custom',
        templateKey: 'date',
        sortable: true,
      },
    ];

    this.tableActions = [
      {
        label: t('table.actions.view'),
        icon: 'visibility',
        onClick: item => this.onRowClick(item),
      },
      {
        label: t('table.actions.edit'),
        icon: 'edit',
        onClick: item =>
          this.panel.open(String((item as ContractTemplate).id), true),
        visible: () => this.canEdit,
      },
    ];
  }

  loadTemplates(): void {
    this.loading$.next(true);
    this.error$.next(null);
    this.loadRequest?.unsubscribe(); // Only the latest filters count
    this.loadRequest = this.templateService
      .getContractTemplates({
        pageNumber: this.currentPage(),
        pageSize: this.pageSize(),
        searchTerm: this.searchTerm().trim() || undefined,
        contractType: this.contractType() || undefined,
        isActive: this.status() ? this.status() === 'active' : undefined,
        sortBy: this.sortBy(),
        sortDescending: this.sortDescending(),
      })
      .pipe(takeUntil(this.destroy$))
      .subscribe({
        next: ({ items, totalCount, totalPages }) => {
          this.totalItems.set(totalCount);
          this.totalPages.set(totalPages || 1);
          this.templates$.next(items);
          this.loading$.next(false);
        },
        error: error => {
          this.error$.next(error.message || 'Failed to load templates');
          this.loading$.next(false);
        },
      });
  }

  filterBy(filterSignal: WritableSignal<string>, value: string): void {
    filterSignal.set(value ?? '');
    this.loadFirstPage();
  }

  onSortChange(event: { column: string; direction: 'asc' | 'desc' }): void {
    this.sortBy.set(event.column);
    this.sortDescending.set(event.direction === 'desc');
    this.loadFirstPage();
  }

  onPageChange(page: number): void {
    this.currentPage.set(page);
    this.loadTemplates();
  }

  onPageSizeChange(pageSize: number): void {
    this.pageSize.set(pageSize);
    this.loadFirstPage();
  }

  onTemplateCreated(): void {
    this.activeTab.set('list');
    this.loadFirstPage();
  }

  onRowClick = (item: unknown) =>
    this.panel.open(String((item as ContractTemplate).id));
  onRetryLoad = () => this.loadTemplates();

  private loadFirstPage(): void {
    this.currentPage.set(1);
    this.loadTemplates();
  }
}
