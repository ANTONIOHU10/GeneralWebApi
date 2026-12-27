// Path: GeneralWebApi/Frontend/general-frontend/src/app/features/employee-documents/document-fields.ts
import { Observable } from 'rxjs';
import {
  DetailField,
  FormConfig,
  FormField,
  FormValues,
  SelectOption,
} from '../../Shared/components/base';
import { Translator } from '../../Shared/utils/translator';
import {
  EmployeeDocument,
  IDENTITY_DOCUMENT_TYPES,
} from 'app/contracts/employee-documents/employee-document.model';
import { getToday } from '../contracts/contract-dates';
import {
  DocumentField,
  DocumentKind,
  addYears,
  getTypeLabelKey,
  getValue,
} from './document-kinds';

type LoadEmployees = (searchTerm: string) => Observable<SelectOption[]>;

/**
 * Form to add a document of this kind, or to edit the given one
 */
export function getDocumentForm(
  kind: DocumentKind,
  t: Translator,
  employees: LoadEmployees,
  document?: EmployeeDocument | null
): FormConfig {
  const text = (key: string) => t(`employeeDocuments.${kind.key}.${key}`);
  return {
    sections: [
      {
        key: 'employee',
        title: t('employeeDocuments.employee'),
        description: text('employeeDescription'),
        order: 0,
      },
      {
        key: 'document',
        title: t('common.details'),
        description: text('description'),
        order: 1,
      },
    ],
    fields: [
      {
        key: 'employeeId',
        type: 'select',
        label: t('employeeDocuments.employee'),
        required: true,
        showAsCard: true,
        options: document
          ? [{ value: document.employeeId, label: getEmployeeName(document) }]
          : [],
        loadOptions: employees,
        section: 'employee',
        colSpan: 2,
      },
      ...kind.fields.map(field => toFormField(field, t, document)),
    ],
    summary: {
      title: t('employeeDocuments.summary'),
      items: [
        { key: 'employeeId' },
        { key: kind.columns.title },
        { key: kind.columns.issuer },
        { key: kind.columns.date },
      ],
    },
    submitButtonText: text('add'),
  };
}

export function getDocumentValues(
  kind: DocumentKind,
  document?: EmployeeDocument | null
): FormValues {
  const values: FormValues = { employeeId: document?.employeeId ?? null };
  for (const { key, type } of kind.fields) {
    const value = document ? getValue(document, key) : null;
    values[key] =
      type === 'datepicker'
        ? String(value ?? '').slice(0, 10) || null
        : (value ?? (type === 'select' ? null : ''));
  }
  return values;
}

export function toDocumentRequest(
  kind: DocumentKind,
  values: FormValues
): Record<string, unknown> {
  const request: Record<string, unknown> = {
    employeeId: Number(values['employeeId']),
  };
  for (const { key, type } of kind.fields) {
    const text = String(values[key] ?? '').trim();
    request[key] = type === 'datepicker' ? text || null : text;
  }
  return request;
}

/** The same fields as in the form */
export function getDocumentDetails(
  kind: DocumentKind,
  t: Translator,
  document: EmployeeDocument,
  formatDay: (day: string) => string
): DetailField[] {
  return kind.fields.map(({ key, type, url }) => {
    const value = String(getValue(document, key) ?? '');
    const label = getFieldLabel(t, key);
    switch (type) {
      case 'datepicker':
        return { label, value: value && formatDay(value) };
      case 'select':
        return { label, value: t(getTypeLabelKey(value)) };
      case 'textarea':
        return { label, value, type: value ? 'block' : 'text' };
      default:
        return { label, value, href: url ? value : undefined };
    }
  });
}

export function getEmployeeName(document: EmployeeDocument): string {
  return document.employeeName || `#${document.employeeId}`;
}

export function getFieldLabel(t: Translator, key: string): string {
  return t(`employeeDocuments.fields.${key}`);
}

function toFormField(
  field: DocumentField,
  t: Translator,
  document?: EmployeeDocument | null
): FormField {
  const { key, type, required, maxLength, after } = field;
  return {
    key,
    type,
    label: getFieldLabel(t, key),
    required,
    maxLength,
    rows: 3,
    options: type === 'select' ? getTypeOptions(t, document, key) : undefined,
    suggestions: field.years?.map(years => ({
      label: t(`employeeDocuments.years.${years}`),
      value: values =>
        values[after!] ? addYears(String(values[after!]), years) : null,
    })),
    placeholder: field.url ? 'https://' : undefined,
    validator: (value, values) => {
      const text = String(value ?? '').trim();
      if (!text) return null;
      if (field.past && text > getToday()) {
        return t('employeeDocuments.inFuture');
      }
      if (after && values[after] && text <= String(values[after])) {
        return t('employeeDocuments.tooEarly', {
          field: getFieldLabel(t, after),
        });
      }
      return field.url && !/^https?:\/\/[^\s/]+/i.test(text)
        ? t('employeeDocuments.invalidUrl')
        : null;
    },
    section: 'document',
    colSpan: field.wide ? 2 : 1,
  };
}

function getTypeOptions(
  t: Translator,
  document: EmployeeDocument | null | undefined,
  key: string
): SelectOption[] {
  const current = document ? [String(getValue(document, key))] : [];
  return [...new Set([...IDENTITY_DOCUMENT_TYPES, ...current])].map(value => ({
    value,
    label: t(getTypeLabelKey(value)),
  }));
}
