import { ComponentFixture, TestBed } from '@angular/core/testing';
import { provideTranslationKeys } from '../../../../../testing/translation';
import { LocaleService } from '@core/services/locale.service';
import {
  BaseFormComponent,
  FormConfig,
  FormValues,
} from './base-form.component';

const CONFIG: FormConfig = {
  fields: [
    { key: 'name', type: 'input', label: 'Name', required: true },
    {
      key: 'type',
      type: 'select',
      label: 'Type',
      options: [
        { value: 'Fixed', label: 'Fixed' },
        { value: 'Indefinite', label: 'Indefinite' },
      ],
    },
    {
      key: 'reason',
      type: 'input',
      label: 'Reason',
      required: true,
      visibleWhen: values => values['type'] === 'Fixed',
    },
    { key: 'min', type: 'number', label: 'Minimum' },
    {
      key: 'max',
      type: 'number',
      label: 'Maximum',
      validator: (value, values) =>
        Number(value) < Number(values['min']) ? 'below the minimum' : null,
    },
  ],
};

describe('BaseFormComponent', () => {
  let fixture: ComponentFixture<BaseFormComponent>;
  let form: BaseFormComponent;
  let sent: FormValues[];

  beforeEach(() => {
    TestBed.configureTestingModule({
      imports: [BaseFormComponent],
      providers: [
        provideTranslationKeys(),
        { provide: LocaleService, useValue: {} },
      ],
    });
    fixture = TestBed.createComponent(BaseFormComponent);
    form = fixture.componentInstance;
    sent = [];
    form.formSubmit.subscribe(values => sent.push(values));
    fixture.componentRef.setInput('config', CONFIG);
    fixture.detectChanges();
  });

  const isShown = (key: string) =>
    !!fixture.nativeElement.querySelector(`[data-field="${key}"]`);

  it('does not send a form with a missing value and says which one', () => {
    form.submit();
    fixture.detectChanges();
    expect(sent).toEqual([]);
    expect(form.getFieldError('name')).toBe('form.errors.required');
    expect(fixture.nativeElement.textContent).toContain('form.errors.required');
  });

  it('checks a field only while it is shown, and sends null for it otherwise', () => {
    form.setFieldValue('name', 'Contract');
    form.setFieldValue('type', 'Fixed');
    fixture.detectChanges();
    expect(isShown('reason')).toBe(true);
    form.submit();
    expect(sent).toEqual([]);

    form.setFieldValue('reason', 'Replacement');
    form.setFieldValue('type', 'Indefinite');
    fixture.detectChanges();
    expect(isShown('reason')).toBe(false);
    form.submit();
    expect(sent).toHaveLength(1);
    expect(sent[0]['reason']).toBeNull();
  });

  it('sends numbers as numbers and text without spaces around it', () => {
    form.setFieldValue('name', '  Contract ');
    form.setFieldValue('min', '5');
    form.setFieldValue('max', '');
    form.setFieldValue('max', '7.5');
    form.submit();
    expect(sent[0]).toMatchObject({ name: 'Contract', min: 5, max: 7.5 });
  });

  it('checks a field again when another one changes', () => {
    form.setFieldValue('name', 'Contract');
    form.setFieldValue('max', 5);
    expect(form.form.valid).toBe(true);
    form.setFieldValue('min', 10);
    form.submit();
    expect(sent).toEqual([]);
    expect(form.getFieldError('max')).toBe('below the minimum');
  });

  it('keeps what was typed when only the texts change', () => {
    const name = form.getFormControl('name');
    name.setValue('Typed');
    name.markAsDirty();
    fixture.componentRef.setInput('config', { fields: [...CONFIG.fields] });
    fixture.detectChanges();
    expect(form.form.getRawValue()['name']).toBe('Typed');
    expect(form.isDirty()).toBe(true);
  });

  it('cannot be sent twice while saving', () => {
    form.setFieldValue('name', 'Contract');
    fixture.componentRef.setInput('loading', true);
    fixture.detectChanges();
    form.submit();
    expect(sent).toEqual([]);
  });
});
