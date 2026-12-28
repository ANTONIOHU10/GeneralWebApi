// Path: GeneralWebApi/Frontend/general-frontend/src/app/shared/components/base/base-table/base-table.component.ts
import {
  Component,
  Input,
  Output,
  EventEmitter,
  TemplateRef,
  OnInit,
  OnChanges,
  ChangeDetectorRef,
  ContentChild,
  AfterContentInit,
  inject,
} from '@angular/core';
import { CommonModule } from '@angular/common';
import { FormsModule } from '@angular/forms';
import { BaseSearchComponent } from '../base-search/base-search.component';
import { BaseLoadingComponent } from '../base-loading/base-loading.component';
import { BaseEmptyComponent } from '../base-empty/base-empty.component';
import { BasePaginationComponent } from '../base-pagination/base-pagination.component';
import {
  BaseDropdownComponent,
  DropdownItem,
} from '../base-dropdown/base-dropdown.component';
import { TranslatePipe } from '@core/pipes/translate.pipe';
import { LocaleService } from '@core/services/locale.service';
import { compareValues } from '../../../utils/local-list';

export interface TableColumn {
  key: string;
  label: string;
  sortable?: boolean;
  width?: string;
  align?: 'left' | 'center' | 'right';
  type?:
    | 'text'
    | 'code' // Fixed-width text
    | 'number'
    | 'currency'
    | 'date'
    | 'boolean'
    | 'custom';
  muted?: boolean; // Less important text
  wrap?: boolean; // Long text continues on a second line instead of being cut
  emptyText?: string; // Shown muted if there is no value (default: —)
  templateKey?: string; // Key to match with ContentChild template reference
  template?: TemplateRef<unknown>; // Deprecated: kept for backward compatibility
}

export interface TableAction {
  label: string;
  icon?: string;
  variant?:
    | 'primary'
    | 'secondary'
    | 'success'
    | 'warning'
    | 'danger'
    | 'outline'
    | 'ghost';
  disabled?: (item: unknown) => boolean;
  visible?: (item: unknown) => boolean;
  showLabel?: boolean; // Whether to show label text (default: false for icon-only buttons)
  onClick: (item: unknown) => void;
}

export interface TableConfig {
  showHeader?: boolean;
  showFooter?: boolean;
  showPagination?: boolean;
  showSearch?: boolean;
  showActions?: boolean;
  striped?: boolean;
  hoverable?: boolean;
  bordered?: boolean;
  size?: 'small' | 'medium' | 'large';
  loading?: boolean;
  emptyMessage?: string;
  serverSidePagination?: boolean;
  actionsMenu?: boolean; // Show the row actions in a menu instead of icons
}

@Component({
  selector: 'app-base-table',
  standalone: true,
  imports: [
    CommonModule,
    FormsModule,
    BaseSearchComponent,
    BaseLoadingComponent,
    BaseEmptyComponent,
    BasePaginationComponent,
    BaseDropdownComponent,
    TranslatePipe,
  ],
  templateUrl: './base-table.component.html',
  styleUrls: ['./base-table.component.scss'],
})
export class BaseTableComponent implements OnInit, OnChanges, AfterContentInit {
  @Input() title = '';
  @Input() subtitle = '';
  @Input() data: unknown[] = [];
  @Input() columns: TableColumn[] = [];
  @Input() actions: TableAction[] = [];
  @Input() config: TableConfig = {
    showHeader: true,
    showFooter: true,
    showPagination: true,
    showSearch: true,
    showActions: true,
    striped: false,
    hoverable: true,
    bordered: false,
    size: 'medium',
    loading: false,
    emptyMessage: 'No data available',
    serverSidePagination: true,
  };
  @Input() pageSize = 100;
  @Input() customClass = '';
  @Input() currentPage = 1;
  @Input() totalPages = 1;
  @Input() sortColumn = '';
  @Input() sortDirection: 'asc' | 'desc' = 'asc';

  // Use ContentChild to get template references from parent component
  // Template reference names should match the templateKey in TableColumn
  @ContentChild('nameTemplate') nameTemplate?: TemplateRef<unknown>;
  @ContentChild('avatarTemplate') avatarTemplate?: TemplateRef<unknown>;
  @ContentChild('statusTemplate') statusTemplate?: TemplateRef<unknown>;
  @ContentChild('levelTemplate') levelTemplate?: TemplateRef<unknown>;
  @ContentChild('isManagementTemplate')
  isManagementTemplate?: TemplateRef<unknown>;
  @ContentChild('typeTemplate') typeTemplate?: TemplateRef<unknown>;
  @ContentChild('progressTemplate') progressTemplate?: TemplateRef<unknown>;
  @ContentChild('priorityTemplate') priorityTemplate?: TemplateRef<unknown>;
  @ContentChild('salaryTemplate') salaryTemplate?: TemplateRef<unknown>;
  @ContentChild('dateTemplate') dateTemplate?: TemplateRef<unknown>;
  @ContentChild('actionsTemplate') actionsTemplate?: TemplateRef<unknown>;

  // Generic template registry for dynamic template lookup
  private templateRegistry = new Map<string, TemplateRef<unknown>>();

  private cdr = inject(ChangeDetectorRef);
  private localeService = inject(LocaleService);

  @Output() rowClick = new EventEmitter<unknown>();
  @Output() sortChange = new EventEmitter<{
    column: string;
    direction: 'asc' | 'desc';
  }>();
  @Output() pageChange = new EventEmitter<number>();
  @Output() pageSizeChange = new EventEmitter<number>();

  searchQuery = '';
  filteredData: unknown[] = [];
  paginatedData: unknown[] = [];

  // Menu entries of the row whose actions menu is open
  menuItems: DropdownItem[] = [];

  // Configuration objects for child components
  searchConfig = {
    placeholder: 'Search table...',
    debounceTime: 300,
    minLength: 1,
    showClearButton: true,
    showSearchButton: false,
    disabled: false,
  };

  loadingConfig = {
    size: 'md' as const,
    type: 'spinner' as const,
    message: 'Loading...',
    overlay: false,
    centered: true,
    fullHeight: false,
  };

  emptyConfig = {
    type: 'data' as const,
    size: 'md' as const,
    showIcon: true,
    showActionButton: false,
    actionButtonText: 'Add New',
    centered: true,
    fullHeight: false,
  };

  paginationConfig = {
    showFirstLast: true,
    showPrevNext: true,
    showPageNumbers: true,
    maxVisiblePages: 5,
    showInfo: true,
    showPageSize: true,
    pageSizeOptions: [5, 10, 25, 50, 100],
    size: 'medium' as const,
  };

  get containerClass(): string {
    const classes = [
      'base-table-container',
      this.config.size !== 'medium' ? this.config.size : '',
      this.customClass,
    ].filter(Boolean);

    return classes.join(' ');
  }

  get wrapperClass(): string {
    const classes = [
      'table-wrapper',
      this.config.bordered ? 'bordered' : '',
      this.config.striped ? 'striped' : '',
      this.config.hoverable ? 'hoverable' : '',
    ].filter(Boolean);

    return classes.join(' ');
  }

  get tableClass(): string {
    const classes = [
      'base-table',
      this.config.size !== 'medium' ? this.config.size : '',
      this.config.striped ? 'striped' : '',
      this.config.hoverable ? 'hoverable' : '',
      this.config.bordered ? 'bordered' : '',
    ].filter(Boolean);

    return classes.join(' ');
  }

  get totalColumns(): number {
    return this.columns.length + (this.actions.length > 0 ? 1 : 0);
  }

  // get totalPages(): number {
  //   //return Math.ceil(this.filteredData.length / this.pageSize);
  //   return this.totalPagesGet || 1;
  // }

  get startIndex(): number {
    return (this.currentPage - 1) * this.pageSize;
  }

  get endIndex(): number {
    return Math.min(this.startIndex + this.pageSize, this.filteredData.length);
  }

  onPageSizeChange(size: number): void {
    this.pageSize = size;
    this.pageSizeChange.emit(size);
    this.goToPage(1);
  }

  get visiblePages(): number[] {
    const pages: number[] = [];
    const maxVisible = 5;
    const start = Math.max(1, this.currentPage - Math.floor(maxVisible / 2));
    const end = Math.min(this.totalPages, start + maxVisible - 1);

    for (let i = start; i <= end; i++) {
      pages.push(i);
    }

    return pages;
  }

  ngOnInit(): void {
    this.updateData();
  }

  ngOnChanges(): void {
    this.updateData();
  }

  ngAfterContentInit(): void {
    // Register all ContentChild templates in the registry
    // This allows dynamic lookup by templateKey
    if (this.nameTemplate) {
      this.templateRegistry.set('name', this.nameTemplate);
    }
    if (this.avatarTemplate) {
      this.templateRegistry.set('avatar', this.avatarTemplate);
    }
    if (this.statusTemplate) {
      this.templateRegistry.set('status', this.statusTemplate);
    }
    if (this.levelTemplate) {
      this.templateRegistry.set('level', this.levelTemplate);
    }
    if (this.isManagementTemplate) {
      this.templateRegistry.set('isManagement', this.isManagementTemplate);
    }
    if (this.typeTemplate) {
      this.templateRegistry.set('type', this.typeTemplate);
    }
    if (this.progressTemplate) {
      this.templateRegistry.set('progress', this.progressTemplate);
    }
    if (this.priorityTemplate) {
      this.templateRegistry.set('priority', this.priorityTemplate);
    }
    if (this.salaryTemplate) {
      this.templateRegistry.set('salary', this.salaryTemplate);
    }
    if (this.dateTemplate) {
      this.templateRegistry.set('date', this.dateTemplate);
    }
    if (this.actionsTemplate) {
      this.templateRegistry.set('actions', this.actionsTemplate);
    }
  }

  onSearchChange(): void {
    //this.currentPage = 1;
    this.updateData();
  }

  onSort(column: TableColumn): void {
    if (!column.sortable) return;

    if (this.sortColumn === column.key) {
      this.sortDirection = this.sortDirection === 'asc' ? 'desc' : 'asc';
    } else {
      this.sortColumn = column.key;
      this.sortDirection = 'asc';
    }

    this.sortChange.emit({
      column: this.sortColumn,
      direction: this.sortDirection,
    });
    this.updateData();
  }

  goToPage(page: number): void {
    if (page < 1 || page > this.totalPages) return;

    this.currentPage = page;
    this.pageChange.emit(page);
    this.updateData();
  }

  getValue(item: unknown, key: string): unknown {
    return key
      .split('.')
      .reduce((obj: unknown, k) => (obj as Record<string, unknown>)?.[k], item);
  }

  isEmpty(item: unknown, column: TableColumn): boolean {
    const value = this.getValue(item, column.key);
    return value == null || value === '';
  }

  // Text of a cell, "—" if there is no value
  formatValue(item: unknown, column: TableColumn): string {
    const value = this.getValue(item, column.key);
    if (this.isEmpty(item, column)) return column.emptyText ?? '—';

    switch (column.type) {
      case 'date':
        return this.localeService.formatDay(value as string) || '—';
      case 'number':
        return this.localeService.formatNumber(Number(value));
      case 'currency':
        return this.localeService.formatAmount(Number(value));
      default:
        return String(value);
    }
  }

  getSortIcon(columnKey: string): string {
    if (this.sortColumn !== columnKey) return 'unfold_more';
    return this.sortDirection === 'asc'
      ? 'keyboard_arrow_up'
      : 'keyboard_arrow_down';
  }

  getRowClass(item: unknown, index: number): string {
    const classes = [];
    if (this.config.striped && index % 2 === 1) classes.push('striped');
    if (this.rowClick.observed) classes.push('clickable');
    return classes.join(' ');
  }

  getVisibleActions(item: unknown): TableAction[] {
    return this.actions.filter(action => action.visible?.(item) !== false);
  }

  onMenuOpenChange(item: unknown, isOpen: boolean): void {
    if (!isOpen) return;
    this.menuItems = this.getVisibleActions(item).map(action => ({
      label: action.label,
      icon: action.icon,
      danger: action.variant === 'danger',
      disabled: action.disabled?.(item),
      onClick: () => action.onClick(item),
    }));
  }

  getActionClass(action: TableAction): string {
    const classes = ['action-btn'];
    if (action.variant) classes.push(action.variant);
    // Add icon-only class if label is not shown
    if (!action.showLabel) classes.push('icon-only');
    return classes.join(' ');
  }

  getHeaderClass(column: TableColumn): string {
    const classes = ['table-header-cell'];
    if (column.sortable) {
      classes.push('sortable');
    }
    return classes.join(' ');
  }

  getCellClass(column: TableColumn): string {
    const classes = ['table-cell'];
    if (column.type) {
      classes.push(`type-${column.type}`);
    }
    if (column.muted) {
      classes.push('muted');
    }
    if (column.wrap) {
      classes.push('wrap');
    }
    return classes.join(' ');
  }

  // Phones show the label beside each value. The name is the title of its row and needs none
  getPhoneLabel(column: TableColumn): string | null {
    return column.templateKey === 'name' ? null : column.label || null;
  }

  // eslint-disable-next-line @typescript-eslint/no-unused-vars
  trackByFn(index: number, _item: unknown): number {
    return index;
  }

  // Track by function for columns to help Angular track template changes
  trackByColumn(index: number, column: TableColumn): string {
    return column.key || index.toString();
  }

  // Get template for a column using ContentChild or templateKey
  // This method provides a stable reference during change detection
  getColumnTemplate(column: TableColumn): TemplateRef<unknown> | null {
    // First, try to get template using templateKey from ContentChild registry
    if (column.templateKey) {
      const template = this.templateRegistry.get(column.templateKey);
      if (template) {
        return template;
      }
    }

    // Fallback to legacy template property for backward compatibility
    if (column.template) {
      return column.template;
    }

    return null;
  }

  onRowClick(item: unknown): void {
    this.rowClick.emit(item);
  }

  get actionsWidth(): string {
    if (this.config.actionsMenu) return '60px';

    // Calculate width based on icon-only buttons (more compact)
    const iconButtonWidth = 40; // Width per icon button
    const padding = 16; // Cell padding
    return `${this.actions.length * iconButtonWidth + padding}px`;
  }

  private updateData(): void {
    this.filteredData = this.data;
    // 1️⃣ Filter
    // this.filteredData = this.data.filter(item => {
    //   if (!this.searchQuery) return true;

    //   return this.columns.some(column => {
    //     const value = this.getValue(item, column.key);
    //     return String(value)
    //       .toLowerCase()
    //       .includes(this.searchQuery.toLowerCase());
    //   });
    // });

    // 2️⃣ Sort, unless the parent does it
    if (this.sortColumn && !this.sortChange.observed) {
      const sign = this.sortDirection === 'asc' ? 1 : -1;
      this.filteredData = [...this.data].sort(
        (a, b) =>
          sign *
          compareValues(
            this.getValue(a, this.sortColumn),
            this.getValue(b, this.sortColumn)
          )
      );
    }

    // 3️⃣ Pagination（🔥 关键判断）
    if (this.config.serverSidePagination) {
      // ✅ 后端已分页：直接展示
      this.paginatedData = [...this.filteredData];
    } else {
      // ❌ 前端分页（老模式）
      this.totalPages = Math.max(
        1,
        Math.ceil(this.filteredData.length / this.pageSize)
      );
      this.currentPage = Math.min(this.currentPage, this.totalPages);
      const start = this.startIndex;
      const end = this.endIndex;
      this.paginatedData = this.filteredData.slice(start, end);
    }
  }
}
