// Path: GeneralWebApi/Frontend/general-frontend/src/app/Shared/components/base/base-form/base-form.component.ts
import {
  Component,
  ElementRef,
  EventEmitter,
  Input,
  OnChanges,
  OnDestroy,
  Output,
  SimpleChanges,
  inject,
} from '@angular/core';
import { NgTemplateOutlet } from '@angular/common';
import {
  AbstractControl,
  FormControl,
  FormGroup,
  ReactiveFormsModule,
  ValidationErrors,
  ValidatorFn,
  Validators,
} from '@angular/forms';
import { Observable, Subject, Subscription, of, timer } from 'rxjs';
import { catchError, debounce, switchMap, takeUntil } from 'rxjs/operators';
import { BaseAvatarComponent } from '../base-avatar/base-avatar.component';
import { BaseButtonComponent } from '../base-button/base-button.component';
import { BaseCheckboxComponent } from '../base-checkbox/base-checkbox.component';
import { BaseDatepickerComponent } from '../base-datepicker/base-datepicker.component';
import { BaseInputComponent } from '../base-input/base-input.component';
import {
  BaseRadioComponent,
  RadioOption,
} from '../base-radio/base-radio.component';
import {
  BaseSelectComponent,
  SelectOption,
} from '../base-select/base-select.component';
import { BaseSwitchComponent } from '../base-switch/base-switch.component';
import { BaseTextareaComponent } from '../base-textarea/base-textarea.component';
import { getInitials } from '../../../utils/initials';
import { LocaleService } from '@core/services/locale.service';
import { TranslationService } from '@core/services/translation.service';
import { TranslatePipe } from '@core/pipes/translate.pipe';

/**
 * Form field type definitions
 */
export type FormFieldType =
  | 'input'
  | 'select'
  | 'textarea'
  | 'checkbox'
  | 'radio'
  | 'datepicker'
  | 'switch'
  | 'number';

export type FormValues = Record<string, unknown>;

/**
 * Button below a field that fills it in
 */
export interface FormSuggestion {
  label: string;
  value: (values: FormValues) => unknown;
}

/**
 * Form field configuration interface
 */
export interface FormField {
  // Field identification
  key: string;
  type: FormFieldType;
  label: string;
  placeholder?: string;
  hint?: string;

  // Field properties
  required?: boolean;
  disabled?: boolean;
  readonly?: boolean;
  hidden?: boolean;
  /** Show the field only for these values. Its value is null while hidden. */
  visibleWhen?: (values: FormValues) => boolean;

  // Layout properties
  colSpan?: number; // Grid column span
  section?: string; // Section/group name
  order?: number; // Display order within section

  // Type-specific properties
  // For input/textarea
  inputType?: 'text' | 'email' | 'password' | 'tel' | 'url' | 'number';
  min?: number;
  max?: number;
  step?: number;
  maxLength?: number;
  prefixIcon?: string;
  /** Text in a box before the value, for example a currency */
  prefixText?: string;
  suffixIcon?: string;
  clearable?: boolean;
  suggestions?: FormSuggestion[];

  // For select
  options?: SelectOption[];
  searchable?: boolean;
  multiple?: boolean;
  /** Search the options on the server. `options` holds those already selected. */
  loadOptions?: (searchTerm: string) => Observable<SelectOption[]>;
  /** Show the selected person as a card with a button to choose another one */
  showAsCard?: boolean;

  // For radio
  radioOptions?: RadioOption[];

  // For textarea
  rows?: number;

  // Custom validation
  validator?: (value: unknown, values: FormValues) => string | null; // Returns error message or null
  validators?: ValidatorFn[]; // Angular validators
  customClass?: string;
}

/**
 * Form section configuration
 */
export interface FormSection {
  /** Optional key to match fields when title is empty */
  key?: string;
  title: string;
  description?: string;
  order?: number;
}

/**
 * Form layout configuration
 */
export interface FormLayoutConfig {
  columns?: number; // Number of columns in grid (default: 2). One when there is no room.
}

/**
 * Box beside the form that repeats what was filled in
 */
export interface FormSummary {
  title: string;
  items: {
    key: string;
    label?: string; // Default: the label of the field
    format?: (value: unknown, values: FormValues) => string;
  }[];
  steps?: { title: string; items: (values: FormValues) => string[] };
}

/**
 * Complete form configuration
 */
export interface FormConfig {
  fields: FormField[];
  sections?: FormSection[];
  layout?: FormLayoutConfig;
  summary?: FormSummary;
  /** false when the buttons are outside of the form, for example in a panel */
  showButtons?: boolean;
  submitButtonText?: string | ((values: FormValues) => string);
  cancelButtonText?: string;
}

interface RemoteOptions {
  search$: Subject<string>;
  options?: SelectOption[];
  loading: boolean;
}

const NO_OPTIONS: SelectOption[] = [];

@Component({
  selector: 'app-base-form',
  standalone: true,
  imports: [
    NgTemplateOutlet,
    ReactiveFormsModule,
    BaseAvatarComponent,
    BaseInputComponent,
    BaseSelectComponent,
    BaseTextareaComponent,
    BaseCheckboxComponent,
    BaseRadioComponent,
    BaseDatepickerComponent,
    BaseButtonComponent,
    BaseSwitchComponent,
    TranslatePipe,
  ],
  templateUrl: './base-form.component.html',
  styleUrls: ['./base-form.component.scss'],
})
export class BaseFormComponent implements OnChanges, OnDestroy {
  private element: ElementRef<HTMLElement> = inject(ElementRef);
  private localeService = inject(LocaleService);
  private translationService = inject(TranslationService);
  private destroy$ = new Subject<void>();
  private formChanges?: Subscription;

  @Input() config: FormConfig = { fields: [] };
  @Input() formData: FormValues = {};
  @Input() loading = false;
  @Input() fieldLoading: Record<string, boolean> = {}; // Field-specific loading states

  @Output() formSubmit = new EventEmitter<FormValues>();
  @Output() formCancel = new EventEmitter<void>();
  @Output() fieldChange = new EventEmitter<{ key: string; value: unknown }>();
  @Output() formValid = new EventEmitter<boolean>();
  @Output() fieldDropdownOpen = new EventEmitter<{ key: string }>();

  readonly getInitials = getInitials;
  readonly formId = `form-${Math.random().toString(36).slice(2, 11)}`;

  form = new FormGroup<Record<string, FormControl>>({});
  sections: { section: FormSection; fields: FormField[] }[] = [];

  /** Some fields can stay empty and others not: tell which ones */
  private showOptional = false;
  private remoteOptions = new Map<string, RemoteOptions>();
  /** Selected options, which are not always in the options found last */
  private chosenOptions = new Map<string, SelectOption[]>();

  ngOnChanges(changes: SimpleChanges): void {
    if (changes['config']) {
      this.initializeForm();
    } else if (changes['formData']) {
      this.updateFormValues();
    } else if (changes['loading']) {
      this.updateDisabledState();
    }
  }

  ngOnDestroy(): void {
    this.destroy$.next();
    this.destroy$.complete();
  }

  // ----- Used by the parent -----

  /** True once the user changed something */
  isDirty(): boolean {
    return this.form.dirty;
  }

  setFieldValue(key: string, value: unknown): void {
    this.form.get(key)?.setValue(value);
  }

  submit(): void {
    this.onSubmit();
  }

  // ----- Building the form -----

  private initializeForm(): void {
    this.buildFormGroup();
    this.groupFieldsBySection();
    this.updateDisabledState();
    this.subscribeToFormChanges();
  }

  /**
   * Build FormGroup from field configuration. What the user typed stays when only
   * the configuration changes, for example after a change of the language.
   */
  private buildFormGroup(): void {
    const previous = this.form;
    const fields = this.config.fields.filter(field => !field.hidden);
    const controls: Record<string, FormControl> = {};

    fields.forEach(field => {
      const before = previous.get(field.key);
      const value = before?.dirty
        ? before.value
        : (this.formData[field.key] ?? this.getDefaultValue(field));
      const control = new FormControl(value, this.getValidators(field));
      if (before?.dirty) control.markAsDirty();
      if (before?.touched) control.markAsTouched();
      controls[field.key] = control;

      if (field.loadOptions && !this.remoteOptions.has(field.key)) {
        this.setupRemoteOptions(field.key);
      }
    });

    this.form = new FormGroup(controls);
    const inputs = fields.filter(field => !this.isToggle(field));
    this.showOptional = inputs.some(field => field.required);
  }

  private getValidators(field: FormField): ValidatorFn[] {
    const validators: ValidatorFn[] = [...(field.validators ?? [])];
    if (field.required) validators.push(Validators.required);
    if (field.validator) {
      validators.push(this.createValidatorFromFunction(field.validator));
    }
    if (field.inputType === 'email') validators.push(Validators.email);
    if (field.maxLength) validators.push(Validators.maxLength(field.maxLength));
    if (field.min !== undefined) validators.push(Validators.min(field.min));
    if (field.max !== undefined) validators.push(Validators.max(field.max));
    return validators;
  }

  /**
   * Convert custom validator function to Angular ValidatorFn
   */
  private createValidatorFromFunction(
    validatorFn: NonNullable<FormField['validator']>
  ): ValidatorFn {
    return (control: AbstractControl): ValidationErrors | null => {
      const values = (control.parent as FormGroup | null)?.getRawValue() ?? {};
      const error = validatorFn(control.value, values);
      return error ? { custom: { message: error } } : null;
    };
  }

  /**
   * Get default value for a field based on its type
   */
  private getDefaultValue(field: FormField): unknown {
    switch (field.type) {
      case 'checkbox':
      case 'switch':
        return false;
      case 'number':
        return null;
      case 'select':
        return field.multiple ? [] : null;
      default:
        return '';
    }
  }

  private groupFieldsBySection(): void {
    const byOrder = (a: { order?: number }, b: { order?: number }) =>
      (a.order ?? 0) - (b.order ?? 0);
    const fields = this.config.fields
      .filter(field => !field.hidden)
      .sort(byOrder);
    const sections = [...(this.config.sections ?? [])].sort(byOrder);
    const isIn = (field: FormField, section: FormSection) =>
      field.section === (section.key ?? section.title);

    this.sections = [
      // Fields without a section come first
      {
        section: { title: '' },
        fields: fields.filter(field => !sections.some(s => isIn(field, s))),
      },
      ...sections.map(section => ({
        section,
        fields: fields.filter(field => isIn(field, section)),
      })),
    ].filter(group => group.fields.length > 0);
  }

  /**
   * Update form values from external formData
   */
  private updateFormValues(): void {
    Object.entries(this.formData).forEach(([key, value]) => {
      const control = this.form.get(key);
      if (!control) return;
      control.setValue(value, { emitEvent: false });
      control.markAsPristine();
    });
    this.updateDisabledState();
    this.subscribeToFormChanges();
  }

  /**
   * Fields that are not shown are not validated either
   */
  private updateDisabledState(): void {
    const values = this.form.getRawValue();
    this.config.fields.forEach(field => {
      const control = this.form.get(field.key);
      if (!control) return;

      const disable =
        !!field.disabled || this.loading || !this.isVisible(field, values);
      if (disable && control.enabled) {
        control.disable({ emitEvent: false });
      } else if (!disable && control.disabled) {
        control.enable({ emitEvent: false });
      }
    });
  }

  private subscribeToFormChanges(): void {
    let previous = this.form.getRawValue();
    this.formChanges?.unsubscribe();
    this.formChanges = this.form.valueChanges
      .pipe(takeUntil(this.destroy$))
      .subscribe(() => {
        const values = this.form.getRawValue();
        const changed = Object.keys(values).filter(
          key => values[key] !== previous[key]
        );
        previous = values;

        this.updateDisabledState();
        this.validateRelatedFields();
        changed.forEach(key =>
          this.fieldChange.emit({ key, value: values[key] })
        );
        this.formValid.emit(this.form.valid);
      });
    this.formValid.emit(this.form.valid);
  }

  /** A custom validator can depend on the values of other fields */
  private validateRelatedFields(): void {
    this.config.fields
      .filter(field => field.validator || field.validators)
      .forEach(field =>
        this.form.get(field.key)?.updateValueAndValidity({ emitEvent: false })
      );
  }

  // ----- Options of the selects -----

  private setupRemoteOptions(key: string): void {
    const state: RemoteOptions = { search$: new Subject(), loading: false };
    this.remoteOptions.set(key, state);
    state.search$
      .pipe(
        debounce(searchTerm => timer(searchTerm ? 300 : 0)),
        switchMap(searchTerm => {
          state.loading = true;
          const field = this.config.fields.find(f => f.key === key);
          return (field?.loadOptions?.(searchTerm) ?? of(NO_OPTIONS)).pipe(
            catchError(() => of(NO_OPTIONS))
          );
        }),
        takeUntil(this.destroy$)
      )
      .subscribe(options => {
        state.options = options;
        state.loading = false;
      });
  }

  getOptions(field: FormField): SelectOption[] {
    return (
      this.remoteOptions.get(field.key)?.options ?? field.options ?? NO_OPTIONS
    );
  }

  isLoadingOptions(field: FormField): boolean {
    return (
      this.remoteOptions.get(field.key)?.loading ||
      this.fieldLoading[field.key] ||
      false
    );
  }

  onDropdownOpen(field: FormField): void {
    this.remoteOptions.get(field.key)?.search$.next('');
    this.fieldDropdownOpen.emit({ key: field.key });
  }

  onOptionSearch(field: FormField, searchTerm: string): void {
    this.remoteOptions.get(field.key)?.search$.next(searchTerm.trim());
  }

  onOptionSelected(
    field: FormField,
    option: SelectOption | SelectOption[]
  ): void {
    this.chosenOptions.set(field.key, [option].flat());
  }

  /** The option of a field that is shown as a card */
  getChosenOption(field: FormField): SelectOption | undefined {
    return this.findOption(field, this.form.get(field.key)?.value);
  }

  clearChosenOption(field: FormField): void {
    const control = this.form.get(field.key);
    control?.setValue(null);
    control?.markAsDirty();
    setTimeout(() => this.focusField(field.key));
  }

  private findOption(
    field: FormField,
    value: unknown
  ): SelectOption | undefined {
    if (value === null || value === undefined) return undefined;
    return [
      ...(this.chosenOptions.get(field.key) ?? []),
      ...(field.options ?? []),
      ...this.getOptions(field),
    ].find(option => String(option.value) === String(value));
  }

  // ----- Used by the template -----

  isVisible(field: FormField, values = this.form.getRawValue()): boolean {
    return !field.visibleWhen || field.visibleWhen(values);
  }

  hasVisibleFields(fields: FormField[]): boolean {
    return fields.some(field => this.isVisible(field));
  }

  isOptional(field: FormField): boolean {
    return (
      this.showOptional &&
      !field.required &&
      !field.readonly &&
      !field.disabled &&
      !this.isToggle(field)
    );
  }

  getColumnSpan(field: FormField): string {
    const columns = this.config.layout?.columns ?? 2;
    return `span ${Math.min(field.colSpan ?? 1, columns)}`;
  }

  getFormControl(key: string): FormControl {
    return this.form.get(key) as FormControl;
  }

  applySuggestion(field: FormField, suggestion: FormSuggestion): void {
    const control = this.getFormControl(field.key);
    control.setValue(suggestion.value(this.form.getRawValue()));
    control.markAsDirty();
  }

  /** What was filled in so far, for the box beside the form */
  getSummary(): { label: string; value: string }[] {
    const values = this.form.getRawValue();
    return (this.config.summary?.items ?? []).flatMap(item => {
      const field = this.config.fields.find(f => f.key === item.key);
      if (!field || !this.isVisible(field, values)) return [];
      const value = values[item.key];
      return {
        label: item.label ?? field.label,
        value:
          (item.format
            ? item.format(value, values)
            : this.getDisplayValue(field, value)) || '—',
      };
    });
  }

  getSubmitText(): string {
    const text = this.config.submitButtonText;
    return (
      (typeof text === 'function' ? text(this.form.getRawValue()) : text) ||
      this.translate('common.save')
    );
  }

  getSteps(): string[] {
    return this.config.summary?.steps?.items(this.form.getRawValue()) ?? [];
  }

  private getDisplayValue(field: FormField, value: unknown): string {
    if (this.isToggle(field)) {
      return this.translate(value ? 'common.yes' : 'common.no');
    }
    if (value === null || value === undefined || value === '') return '';
    if (field.type === 'select') {
      return [value]
        .flat()
        .map(one => this.findOption(field, one)?.label)
        .filter(Boolean)
        .join(', ');
    }
    if (field.type === 'radio') {
      return (
        field.radioOptions?.find(option => option.value === value)?.label ?? ''
      );
    }
    if (field.type === 'datepicker') {
      return this.localeService.formatDay(value as string);
    }
    if (field.type === 'number') {
      const number = this.localeService.formatNumber(Number(value));
      return [field.prefixText, number].filter(Boolean).join(' ');
    }
    return String(value);
  }

  getFieldError(key: string): string {
    const control = this.form.get(key);
    if (!control?.errors || !control.touched) return '';

    const { errors } = control;
    if (errors['required']) return this.translate('form.errors.required');
    if (errors['custom']?.message) return errors['custom'].message;
    if (errors['email']) return this.translate('form.errors.email');
    if (errors['minlength']) {
      return this.translate('form.errors.minLength', {
        count: errors['minlength'].requiredLength,
      });
    }
    if (errors['maxlength']) {
      return this.translate('form.errors.maxLength', {
        count: errors['maxlength'].requiredLength,
      });
    }
    if (errors['min']) {
      return this.translate('form.errors.min', { value: errors['min'].min });
    }
    if (errors['max']) {
      return this.translate('form.errors.max', { value: errors['max'].max });
    }
    return this.translate('form.errors.invalid');
  }

  onSubmit(): void {
    if (this.loading) return;

    if (this.form.invalid) {
      this.form.markAllAsTouched();
      const invalid = this.sections
        .flatMap(group => group.fields)
        .find(field => this.form.get(field.key)?.invalid);
      if (invalid) setTimeout(() => this.focusField(invalid.key));
      return;
    }
    this.formSubmit.emit(this.getValues());
  }

  onCancel(): void {
    this.formCancel.emit();
  }

  /** Includes disabled fields. Numbers are numbers, and hidden fields are null. */
  private getValues(): FormValues {
    const raw = this.form.getRawValue();
    const values: FormValues = { ...raw };
    this.config.fields.forEach(field => {
      if (!(field.key in raw)) return;
      const value = raw[field.key];
      if (!this.isVisible(field, raw)) {
        values[field.key] = null;
      } else if (field.type === 'number' || field.inputType === 'number') {
        values[field.key] =
          value === null || value === '' ? null : Number(value);
      } else if (typeof value === 'string' && field.inputType !== 'password') {
        values[field.key] = value.trim();
      }
    });
    return values;
  }

  private focusField(key: string): void {
    this.element.nativeElement
      .querySelector<HTMLElement>(
        `[data-field="${key}"] :is(input, textarea, button, [tabindex="0"])`
      )
      ?.focus();
  }

  private isToggle(field: FormField): boolean {
    return field.type === 'checkbox' || field.type === 'switch';
  }

  private translate(
    key: string,
    params?: Record<string, string | number>
  ): string {
    return this.translationService.translate(key, params);
  }
}
