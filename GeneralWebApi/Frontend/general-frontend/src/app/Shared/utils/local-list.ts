// Path: GeneralWebApi/Frontend/general-frontend/src/app/Shared/utils/local-list.ts
import { computed, signal } from '@angular/core';

/**
 * Search, filter, sort and page a list that is loaded completely.
 * Lists that are paged by the backend don't need it.
 */
export class LocalList<T extends object> {
  readonly all = signal<T[]>([]);
  readonly searchTerm = signal('');
  readonly sortColumn = signal('');
  readonly sortDirection = signal<'asc' | 'desc'>('asc');
  readonly pageSize = signal(10);
  private readonly requestedPage = signal(1);

  /**
   * @param searchText text of an item in which the search term is looked up
   * @param matches further filters, may read signals
   */
  constructor(
    private readonly searchText: (item: T) => string,
    private readonly matches: (item: T) => boolean = () => true
  ) {}

  readonly filtered = computed(() => {
    const term = this.searchTerm().trim().toLowerCase();
    const items = this.all().filter(
      item =>
        this.matches(item) &&
        (!term || this.searchText(item).toLowerCase().includes(term))
    );

    const column = this.sortColumn();
    if (!column) return items;
    const sign = this.sortDirection() === 'asc' ? 1 : -1;
    return items.sort(
      (a, b) => sign * compareValues(getValue(a, column), getValue(b, column))
    );
  });

  readonly totalItems = computed(() => this.filtered().length);
  readonly totalPages = computed(() =>
    Math.max(1, Math.ceil(this.totalItems() / this.pageSize()))
  );
  // Stays valid when rows disappear
  readonly currentPage = computed(() =>
    Math.min(this.requestedPage(), this.totalPages())
  );
  readonly page = computed(() => {
    const start = (this.currentPage() - 1) * this.pageSize();
    return this.filtered().slice(start, start + this.pageSize());
  });

  search(term: string): void {
    this.searchTerm.set(term);
    this.goToPage(1);
  }

  sort(event: { column: string; direction: 'asc' | 'desc' }): void {
    this.sortColumn.set(event.column);
    this.sortDirection.set(event.direction);
    this.goToPage(1);
  }

  goToPage(page: number): void {
    this.requestedPage.set(page);
  }

  setPageSize(pageSize: number): void {
    this.pageSize.set(pageSize);
    this.goToPage(1);
  }
}

function getValue(item: object, key: string): unknown {
  return (item as Record<string, unknown>)[key];
}

/** Numbers by value, everything else as text. Empty values come first. */
export function compareValues(a: unknown, b: unknown): number {
  if (typeof a === 'number' && typeof b === 'number') return a - b;
  return String(a ?? '').localeCompare(String(b ?? ''));
}
