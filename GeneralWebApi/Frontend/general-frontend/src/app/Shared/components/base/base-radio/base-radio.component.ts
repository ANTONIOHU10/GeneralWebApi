// Path: GeneralWebApi/Frontend/general-frontend/src/app/shared/components/base/base-radio/base-radio.component.ts
import {
  Component,
  Input,
  Output,
  EventEmitter,
  forwardRef,
} from '@angular/core';
import { ControlValueAccessor, NG_VALUE_ACCESSOR } from '@angular/forms';

export interface RadioOption {
  value: string | number;
  label: string;
  /** With a description the options are shown as cards */
  description?: string;
  disabled?: boolean;
}

@Component({
  selector: 'app-base-radio',
  standalone: true,
  templateUrl: './base-radio.component.html',
  styleUrls: ['./base-radio.component.scss'],
  providers: [
    {
      provide: NG_VALUE_ACCESSOR,
      useExisting: forwardRef(() => BaseRadioComponent),
      multi: true,
    },
  ],
})
export class BaseRadioComponent implements ControlValueAccessor {
  @Input() label = '';
  @Input() name = `radio-${Math.random().toString(36).slice(2, 11)}`;
  @Input() options: RadioOption[] = [];
  @Input() layout: 'vertical' | 'horizontal' = 'vertical';
  @Input() disabled = false;
  @Input() hint = '';
  @Input() error = '';
  @Input() customClass = '';

  @Output() selectionChange = new EventEmitter<string | number>();

  value: string | number | null = null;
  // eslint-disable-next-line @typescript-eslint/no-unused-vars
  private onChange = (_value: string | number) => {
    // ControlValueAccessor implementation
  };
  private onTouched = () => {
    // ControlValueAccessor implementation
  };

  onRadioChange(option: RadioOption): void {
    this.value = option.value;
    this.onChange(option.value);
    this.onTouched();
    this.selectionChange.emit(option.value);
  }

  // ControlValueAccessor implementation
  writeValue(value: string | number | null): void {
    this.value = value;
  }

  registerOnChange(fn: (value: string | number) => void): void {
    this.onChange = fn;
  }

  registerOnTouched(fn: () => void): void {
    this.onTouched = fn;
  }

  setDisabledState(isDisabled: boolean): void {
    this.disabled = isDisabled;
  }
}
