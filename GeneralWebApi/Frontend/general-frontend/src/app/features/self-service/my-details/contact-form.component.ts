// Path: GeneralWebApi/Frontend/general-frontend/src/app/features/self-service/my-details/contact-form.component.ts
import { Component, computed, input, output } from '@angular/core';
import {
  BaseFormComponent,
  FormConfig,
  FormField,
  FormValues,
} from '../../../Shared/components/base';
import { createTranslator } from '../../../Shared/utils/translator';
import { ContactDetails } from '@core/services/contact-change.service';

const ADDRESS_FIELDS = ['address', 'city', 'postalCode', 'country'] as const;

/**
 * Form with the contact details as they should be
 */
@Component({
  selector: 'app-contact-form',
  standalone: true,
  imports: [BaseFormComponent],
  template: `
    <app-base-form
      [config]="formConfig()"
      [formData]="formData()"
      [loading]="loading()"
      (formSubmit)="onSubmit($event)"
      (formCancel)="cancelled.emit()"
    ></app-base-form>
  `,
})
export class ContactFormComponent {
  private t = createTranslator();

  current = input.required<ContactDetails>();
  loading = input(false);

  save = output<ContactDetails>();
  cancelled = output<void>();

  formData = computed<FormValues>(() => {
    const current = this.current();
    return {
      phoneNumber: current.phoneNumber ?? '',
      address: current.address ?? '',
      city: current.city ?? '',
      postalCode: current.postalCode ?? '',
      country: current.country ?? '',
    };
  });

  formConfig = computed<FormConfig>(() => {
    // An address that changes must be complete, one that is missing can stay so
    const address = (
      key: (typeof ADDRESS_FIELDS)[number],
      label: string,
      maxLength: number,
      colSpan?: number
    ): FormField => ({
      key,
      type: 'input',
      label: this.t(`employees.form.${label}`),
      maxLength,
      colSpan,
      section: 'address',
      validator: (value, values) =>
        !clean(value) && this.addressChanged(values)
          ? this.t('selfService.form.addressIncomplete')
          : null,
    });

    return {
      sections: [
        {
          key: 'contact',
          title: this.t('employees.form.phone'),
          description: this.t('selfService.form.description'),
          order: 0,
        },
        {
          key: 'address',
          title: this.t('employees.form.address'),
          description: this.t('selfService.form.addressDescription'),
          order: 1,
        },
      ],
      fields: [
        {
          key: 'phoneNumber',
          type: 'input',
          inputType: 'tel',
          label: this.t('employees.form.phone'),
          maxLength: 20,
          section: 'contact',
          // Same rule as the API
          validator: value => {
            const phone = clean(value);
            const valid =
              /^\+?[\d ()./-]{5,19}$/.test(phone) &&
              phone.replace(/\D/g, '').length >= 5;
            return valid || phone === clean(this.current().phoneNumber)
              ? null
              : this.t('selfService.form.phoneInvalid');
          },
        },
        address('address', 'street', 200, 2),
        address('city', 'city', 50),
        address('postalCode', 'zipCode', 10),
        address('country', 'country', 50),
      ],
      submitButtonText: this.t('selfService.form.send'),
    };
  });

  onSubmit(values: FormValues): void {
    this.save.emit({
      phoneNumber: clean(values['phoneNumber']),
      address: clean(values['address']),
      city: clean(values['city']),
      postalCode: clean(values['postalCode']),
      country: clean(values['country']),
    });
  }

  private addressChanged(values: FormValues): boolean {
    return ADDRESS_FIELDS.some(
      key => clean(values[key]) !== clean(this.current()[key])
    );
  }
}

function clean(value: unknown): string {
  return String(value ?? '').trim();
}
