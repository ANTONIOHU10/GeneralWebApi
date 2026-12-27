// Path: GeneralWebApi/Frontend/general-frontend/src/app/contracts/employee-documents/employee-document.model.ts

/** What the documents of employees have in common */
export interface EmployeeDocument {
  id: number;
  employeeId: number;
  employeeName: string | null;
  // Only in the details
  createdAt?: string;
  updatedAt?: string | null;
}

export interface Education extends EmployeeDocument {
  institution: string;
  degree: string;
  fieldOfStudy: string;
  startDate: string;
  endDate: string | null;
  grade: string | null;
  description: string | null;
}

export interface Certification extends EmployeeDocument {
  name: string;
  issuingOrganization: string;
  issueDate: string;
  expiryDate: string | null;
  credentialId: string | null;
  credentialUrl: string | null;
  notes: string | null;
}

export interface IdentityDocument extends EmployeeDocument {
  documentType: string;
  documentNumber: string;
  issueDate: string;
  expirationDate: string;
  issuingAuthority: string;
  issuingPlace: string;
  issuingCountry: string;
  issuingState: string;
  notes: string | null;
}

/** The API stores the type as text, others are possible */
export const IDENTITY_DOCUMENT_TYPES = [
  'IdentityCard',
  'Passport',
  'ResidencePermit',
  'DrivingLicence',
  'HealthCard',
] as const;
