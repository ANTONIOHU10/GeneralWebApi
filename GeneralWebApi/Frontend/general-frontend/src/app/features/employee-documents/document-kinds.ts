// Path: GeneralWebApi/Frontend/general-frontend/src/app/features/employee-documents/document-kinds.ts
import { BadgeVariant } from '../../Shared/components/base';
import { Translator } from '../../Shared/utils/translator';
import {
  Certification,
  Education,
  EmployeeDocument,
  IDENTITY_DOCUMENT_TYPES,
  IdentityDocument,
} from 'app/contracts/employee-documents/employee-document.model';
import {
  addDays,
  addMonths,
  getDaysBetween,
  getToday,
} from '../contracts/contract-dates';

/** Days before the end in which a document expires soon */
const SOON = 30;

/** A field of the form, shown in the details too. Same rules as the API. */
export interface DocumentField {
  key: string;
  type: 'input' | 'textarea' | 'datepicker' | 'select';
  required?: boolean;
  maxLength?: number;
  wide?: boolean;
  /** Days: not after today */
  past?: boolean;
  /** Days: later than the one of this field */
  after?: string;
  /** Years from the `after` day that are suggested */
  years?: number[];
  url?: boolean;
}

/**
 * How the pages show one kind of document. They are the same for all kinds.
 */
export interface DocumentKind<T extends EmployeeDocument = EmployeeDocument> {
  /** Texts are in employeeDocuments.<key> */
  key: 'education' | 'certifications' | 'identityDocuments';
  endpoint: string;
  fields: DocumentField[];
  sort: { column: string; descending: boolean };
  /** Fields by which the columns are sorted. The text of the header is that of the field. */
  columns: { title: string; issuer: string; date: string };
  /** Field with the last day it is valid */
  expiry?: 'expiryDate' | 'expirationDate';
  hasTypes?: boolean;
  getTitle(document: T, t: Translator): string;
  getSubtitle(document: T): string;
  getIssuer(document: T): string;
  getPlace?(document: T): string;
  formatDate(
    document: T,
    formatDay: (day: string) => string,
    t: Translator
  ): string;
}

export const EDUCATION: DocumentKind<Education> = {
  key: 'education',
  endpoint: '/educations',
  fields: [
    { key: 'degree', type: 'input', required: true, maxLength: 100 },
    { key: 'fieldOfStudy', type: 'input', required: true, maxLength: 100 },
    {
      key: 'institution',
      type: 'input',
      required: true,
      maxLength: 200,
      wide: true,
    },
    { key: 'startDate', type: 'datepicker', required: true, past: true },
    { key: 'endDate', type: 'datepicker', after: 'startDate' },
    { key: 'grade', type: 'input', maxLength: 50, wide: true },
    { key: 'description', type: 'textarea', maxLength: 1000, wide: true },
  ],
  sort: { column: 'startDate', descending: true },
  columns: { title: 'degree', issuer: 'institution', date: 'startDate' },
  getTitle: ({ degree }) => degree,
  getSubtitle: ({ fieldOfStudy }) => fieldOfStudy,
  getIssuer: ({ institution }) => institution,
  formatDate: ({ startDate, endDate }, formatDay, t) =>
    `${formatDay(startDate)} – ${endDate ? formatDay(endDate) : t('employeeDocuments.ongoing')}`,
};

export const CERTIFICATIONS: DocumentKind<Certification> = {
  key: 'certifications',
  endpoint: '/certifications',
  fields: [
    { key: 'name', type: 'input', required: true, maxLength: 200, wide: true },
    {
      key: 'issuingOrganization',
      type: 'input',
      required: true,
      maxLength: 200,
      wide: true,
    },
    { key: 'issueDate', type: 'datepicker', required: true, past: true },
    {
      key: 'expiryDate',
      type: 'datepicker',
      after: 'issueDate',
      years: [1, 2, 3],
    },
    { key: 'credentialId', type: 'input', maxLength: 100, wide: true },
    {
      key: 'credentialUrl',
      type: 'input',
      maxLength: 500,
      wide: true,
      url: true,
    },
    { key: 'notes', type: 'textarea', maxLength: 1000, wide: true },
  ],
  sort: { column: 'issueDate', descending: true },
  columns: {
    title: 'name',
    issuer: 'issuingOrganization',
    date: 'expiryDate',
  },
  expiry: 'expiryDate',
  getTitle: ({ name }) => name,
  getSubtitle: ({ credentialId }) => credentialId ?? '',
  getIssuer: ({ issuingOrganization }) => issuingOrganization,
  formatDate: ({ expiryDate }, formatDay, t) =>
    expiryDate ? formatDay(expiryDate) : t('employeeDocuments.noExpiry'),
};

export const IDENTITY_DOCUMENTS: DocumentKind<IdentityDocument> = {
  key: 'identityDocuments',
  endpoint: '/identitydocuments',
  fields: [
    { key: 'documentType', type: 'select', required: true },
    { key: 'documentNumber', type: 'input', required: true, maxLength: 100 },
    { key: 'issueDate', type: 'datepicker', required: true, past: true },
    {
      key: 'expirationDate',
      type: 'datepicker',
      required: true,
      after: 'issueDate',
      years: [2, 5, 10],
    },
    {
      key: 'issuingAuthority',
      type: 'input',
      required: true,
      maxLength: 200,
      wide: true,
    },
    { key: 'issuingPlace', type: 'input', required: true, maxLength: 100 },
    { key: 'issuingState', type: 'input', required: true, maxLength: 100 },
    {
      key: 'issuingCountry',
      type: 'input',
      required: true,
      maxLength: 100,
      wide: true,
    },
    { key: 'notes', type: 'textarea', maxLength: 1000, wide: true },
  ],
  sort: { column: 'expirationDate', descending: false },
  columns: {
    title: 'documentType',
    issuer: 'issuingAuthority',
    date: 'expirationDate',
  },
  expiry: 'expirationDate',
  hasTypes: true,
  getTitle: ({ documentType }, t) => t(getTypeLabelKey(documentType)),
  getSubtitle: ({ documentNumber }) => documentNumber,
  getIssuer: ({ issuingAuthority }) => issuingAuthority,
  getPlace: ({ issuingPlace, issuingCountry }) =>
    [issuingPlace, issuingCountry].filter(Boolean).join(', '),
  formatDate: ({ expirationDate }, formatDay) => formatDay(expirationDate),
};

/** Unknown types are shown as they are */
export function getTypeLabelKey(type: string): string {
  return IDENTITY_DOCUMENT_TYPES.some(known => known === type)
    ? `employeeDocuments.types.${type}`
    : type;
}

export function getValue(document: EmployeeDocument, key: string): unknown {
  return (document as unknown as Record<string, unknown>)[key];
}

/** The label is employeeDocuments.validity.<key> */
export function getValidity(
  kind: DocumentKind,
  document: EmployeeDocument
): { key: string; variant: BadgeVariant } {
  const last = kind.expiry && getValue(document, kind.expiry);
  const days = last ? getDaysBetween(getToday(), String(last)) : Infinity;
  if (days < 0) return { key: 'expired', variant: 'danger' };
  if (days <= SOON) return { key: 'soon', variant: 'warning' };
  return { key: 'valid', variant: 'success' };
}

/** Parameters of the search for the documents with this validity */
export function getValidityFilter(
  kind: DocumentKind,
  validity: string
): Record<string, string> {
  const today = getToday();
  switch (validity) {
    case 'expired':
      return { [`${kind.expiry}To`]: addDays(today, -1) };
    case 'soon':
      return {
        [`${kind.expiry}From`]: today,
        [`${kind.expiry}To`]: addDays(today, SOON),
      };
    default:
      return {};
  }
}

export function addYears(day: string, years: number): string {
  return addMonths(day, years * 12);
}
