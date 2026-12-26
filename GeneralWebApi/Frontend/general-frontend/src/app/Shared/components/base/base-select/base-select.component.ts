// Path: GeneralWebApi/Frontend/general-frontend/src/app/shared/components/base/base-select/base-select.component.ts
import {
  Component,
  Input,
  Output,
  EventEmitter,
  forwardRef,
  OnInit,
  OnChanges,
  SimpleChanges,
  HostListener,
  ElementRef,
  ViewChild,
  inject,
} from '@angular/core';
import { CommonModule } from '@angular/common';
import {
  ControlValueAccessor,
  NG_VALUE_ACCESSOR,
  FormsModule,
} from '@angular/forms';
// Direct import to avoid circular dependency issues
import { BaseLoadingComponent } from '../base-loading/base-loading.component';
import { TranslatePipe } from '@core/pipes/translate.pipe';
import {
  ConnectedPosition,
  OverlayModule,
  ScrollStrategyOptions,
} from '@angular/cdk/overlay';

export interface SelectOption {
  value: unknown;
  label: string;
  description?: string;
  disabled?: boolean;
  icon?: string;
  group?: string;
}

@Component({
  selector: 'app-base-select',
  standalone: true,
  imports: [
    CommonModule,
    FormsModule,
    BaseLoadingComponent,
    OverlayModule,
    TranslatePipe,
  ],
  templateUrl: './base-select.component.html',
  styleUrls: ['./base-select.component.scss'],
  providers: [
    {
      provide: NG_VALUE_ACCESSOR,
      useExisting: forwardRef(() => BaseSelectComponent),
      multi: true,
    },
  ],
})
export class BaseSelectComponent
  implements ControlValueAccessor, OnInit, OnChanges
{
  private readonly elementRef = inject(ElementRef);
  private readonly scrollStrategyOptions = inject(ScrollStrategyOptions);

  @ViewChild('selectWrapper') selectWrapper!: ElementRef<HTMLElement>;

  @Input() label = '';
  @Input() placeholder = '';
  @Input() options: SelectOption[] = [];
  @Input() size: 'small' | 'medium' | 'large' = 'medium';
  @Input() disabled = false;
  @Input() required = false;
  /** Say after the label that the field can stay empty */
  @Input() optional = false;
  @Input() searchable = false;
  /** The options are the result of a search on the server: do not filter them */
  @Input() remoteSearch = false;
  @Input() multiple = false;
  @Input() hint = '';
  @Input() error = '';
  @Input() customClass = '';
  @Input() selectId =
    `select-liquid-${Math.random().toString(36).slice(2, 11)}`;
  @Input() loading = false;

  @Output() selectionChange = new EventEmitter<SelectOption | SelectOption[]>();
  @Output() dropdownOpen = new EventEmitter<void>();
  @Output() dropdownClose = new EventEmitter<void>();
  /** Search text, for options that are loaded page by page from the server */
  @Output() searchChange = new EventEmitter<string>();

  isOpen = false;
  private value: unknown = null;
  selectedOption: SelectOption | null = null; // For single select
  selectedOptions: SelectOption[] = []; // For multiple select
  searchQuery = '';
  filteredOptions: SelectOption[] = [];
  groupedOptions: { name: string; options: SelectOption[] }[] = [];

  /** Overlay positions for dropdown relative to trigger element */
  overlayPositions: ConnectedPosition[] = [
    {
      originX: 'start',
      originY: 'bottom',
      overlayX: 'start',
      overlayY: 'top',
      offsetY: 4,
    },
    {
      originX: 'start',
      originY: 'top',
      overlayX: 'start',
      overlayY: 'bottom',
      offsetY: -4,
    },
  ];

  /** Scroll strategy to reposition overlay on scroll */
  scrollStrategy = this.scrollStrategyOptions.reposition();

  // eslint-disable-next-line @typescript-eslint/no-unused-vars
  private onChange = (_value: unknown) => {
    // ControlValueAccessor implementation
  };
  private onTouched = () => {
    // ControlValueAccessor implementation
  };

  get containerClass(): string {
    const classes = [
      'base-select-container',
      this.size !== 'medium' ? this.size : '',
      this.error ? 'error' : '',
      this.disabled ? 'disabled' : '',
      this.isOpen ? 'dropdown-open' : '', // Add class when dropdown is open
      this.customClass,
    ].filter(Boolean);

    return classes.join(' ');
  }

  get wrapperClass(): string {
    const classes = [
      'select-wrapper',
      this.error ? 'error' : '',
      this.disabled ? 'disabled' : '',
    ].filter(Boolean);

    return classes.join(' ');
  }

  get dropdownClass(): string {
    const classes = ['select-dropdown', this.isOpen ? 'open' : ''].filter(
      Boolean
    );

    return classes.join(' ');
  }

  /** Close dropdown when clicking outside the component */
  @HostListener('document:keydown.escape')
  onEscapeKey(): void {
    if (this.isOpen) this.closeDropdown();
  }

  ngOnInit(): void {
    this.updateFilteredOptions();
  }

  ngOnChanges(changes: SimpleChanges): void {
    // Update filtered options when options change
    this.updateFilteredOptions();
    // The options are often loaded after the value was set
    if (changes['options']) this.selectValue();
  }

  toggleDropdown(): void {
    if (this.disabled) return;

    this.isOpen = !this.isOpen;
    if (this.isOpen) {
      this.searchQuery = '';
      this.updateFilteredOptions();
      this.dropdownOpen.emit();
    } else {
      this.dropdownClose.emit();
    }
  }

  closeDropdown(): void {
    if (!this.isOpen) return;
    this.isOpen = false;
    this.dropdownClose.emit();
  }

  selectOption(option: SelectOption): void {
    if (option.disabled) return;

    if (this.multiple) {
      // Toggle selection for multiple select
      const index = this.selectedOptions.findIndex(
        opt => opt.value === option.value
      );
      if (index >= 0) {
        // Deselect
        this.selectedOptions.splice(index, 1);
      } else {
        // Select
        this.selectedOptions.push(option);
      }

      // Emit array of values
      const values = this.selectedOptions.map(opt => opt.value);
      this.value = values;
      this.onChange(values);
      this.selectionChange.emit([...this.selectedOptions]);
      // Don't close dropdown for multiple select - allow selecting multiple options
    } else {
      // Single select
      this.selectedOption = option;
      this.value = option.value;
      this.onChange(option.value);
      this.selectionChange.emit(option);
      this.closeDropdown();
    }

    this.onTouched();
  }

  isSelected(option: SelectOption): boolean {
    if (this.multiple) {
      return this.selectedOptions.some(opt => opt.value === option.value);
    } else {
      return this.selectedOption?.value === option.value;
    }
  }

  onSearchChange(): void {
    this.updateFilteredOptions();
    this.searchChange.emit(this.searchQuery);
  }

  private updateFilteredOptions(): void {
    let filtered = this.options;

    if (this.searchQuery && !this.remoteSearch) {
      const query = this.searchQuery.toLowerCase();
      filtered = this.options.filter(option =>
        option.label.toLowerCase().includes(query)
      );
    }

    this.filteredOptions = filtered;
    this.groupOptions();
  }

  private groupOptions(): void {
    const groups = new Map<string, SelectOption[]>();

    this.filteredOptions.forEach(option => {
      const groupName = option.group || 'Default';
      if (!groups.has(groupName)) {
        groups.set(groupName, []);
      }
      const group = groups.get(groupName);
      if (group) {
        group.push(option);
      }
    });

    this.groupedOptions = Array.from(groups.entries()).map(
      ([name, options]) => ({
        name: name === 'Default' ? '' : name,
        options,
      })
    );
  }

  // ControlValueAccessor implementation
  writeValue(value: unknown): void {
    this.value = value;
    this.selectValue();
  }

  /**
   * Find the options of the value. An option that is already selected stays,
   * also when it is not in the options any more, for example after a search.
   */
  private selectValue(): void {
    const find = (value: unknown, selected: SelectOption[]) =>
      [...this.options, ...selected].find(option =>
        this.valuesEqual(option.value, value)
      );

    if (this.multiple) {
      const values = Array.isArray(this.value) ? this.value : [];
      this.selectedOptions = values
        .map(value => find(value, this.selectedOptions))
        .filter(option => option !== undefined);
    } else {
      const selected = this.selectedOption ? [this.selectedOption] : [];
      this.selectedOption = find(this.value, selected) ?? null;
    }
  }

  private valuesEqual(a: unknown, b: unknown): boolean {
    // Handle different types (number vs string, etc.)
    if (a === b) return true;
    if (a == null || b == null) return false;
    return String(a) === String(b);
  }

  registerOnChange(fn: (value: unknown) => void): void {
    this.onChange = fn;
  }

  registerOnTouched(fn: () => void): void {
    this.onTouched = fn;
  }

  setDisabledState(isDisabled: boolean): void {
    this.disabled = isDisabled;
  }
}
