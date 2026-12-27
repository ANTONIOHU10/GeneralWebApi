/** The terms that Italian law and the collective agreements care about */
export interface ItalianTerms {
  collectiveAgreement?: string | null;
  jobLevel?: string | null;
  probationLength?: number | null;
  probationUnit?: string | null;
  fixedTermReason?: string | null;
  fixedTermReasonDetails?: string | null;
  isSeasonal?: boolean;
  extensionCount?: number;
}

// Backend contract data format - matches ContractDto
export interface BackendContract extends ItalianTerms {
  id: number;
  employeeId: number;
  employeeName?: string | null;
  departmentName?: string | null; // Only sent for ending contracts
  contractType: string;
  startDate: string;
  endDate?: string | null;
  status: string;
  salary?: number | null;
  notes: string;
  renewalReminderDate?: string | null;
  createdAt: string;
  updatedAt?: string | null;
}

// Frontend contract data format
export interface Contract extends ItalianTerms {
  id: string;
  employeeId: number;
  employeeName?: string | null;
  departmentName?: string | null; // Only sent for ending contracts
  contractType: string;
  startDate: string;
  endDate?: string | null;
  status: string;
  salary?: number | null;
  notes: string;
  renewalReminderDate?: string | null;
  createdAt?: string;
  updatedAt?: string | null;
}

/** The same terms in a request. The API does not care about the case. */
export interface ItalianTermsRequest {
  CollectiveAgreement?: string | null;
  JobLevel?: string | null;
  ProbationLength?: number | null;
  ProbationUnit?: string | null;
  FixedTermReason?: string | null;
  FixedTermReasonDetails?: string | null;
  IsSeasonal?: boolean;
  ExtensionCount?: number;
}

/** Terms to check before they are saved, without an ID for a new contract */
export interface CheckContractRequest extends ItalianTermsRequest {
  Id?: number;
  EmployeeId: number;
  ContractType: string;
  StartDate: string;
  EndDate?: string | null;
}

/** Something the law has against the terms. Only errors cannot be saved. */
export interface ContractTermIssue {
  code: string;
  isError: boolean;
  values: Record<string, string>;
}

// Request DTO for creating contract - matches backend CreateContractDto
export interface CreateContractRequest extends ItalianTermsRequest {
  EmployeeId: number;
  ContractType: string;
  StartDate: string;
  EndDate?: string | null;
  Status?: string;
  Salary?: number | null;
  Notes?: string;
  RenewalReminderDate?: string | null;
  // Approval settings (optional - if provided, contract will be automatically submitted for approval)
  SubmitForApproval?: boolean;
  ApprovalComments?: string | null;
  ApprovalSteps?: ApprovalStepDto[] | null;
}

export interface ApprovalStepDto {
  StepOrder: number;
  StepName: string;
  ApproverUserId?: string | null;
  ApproverUserName?: string | null;
  ApproverRole?: string | null;
}

// Request DTO for updating contract - matches backend UpdateContractDto
export interface UpdateContractRequest extends ItalianTermsRequest {
  Id: number;
  EmployeeId: number;
  ContractType: string;
  StartDate: string;
  EndDate?: string | null;
  Status: string;
  Salary?: number | null;
  Notes?: string;
  RenewalReminderDate?: string | null;
}

/** A PDF of a contract */
export interface ContractFile {
  id: number;
  fileName: string;
  size: number;
  createdAt: string;
}

// D.Lgs. 81/2015, art. 19: collective agreement, own needs, replacement
export const FIXED_TERM_REASONS = [
  'CollectiveAgreement',
  'OwnNeeds',
  'Replacement',
] as const;
export const PROBATION_UNITS = ['Days', 'Months'] as const;

// Contract type options
export const CONTRACT_TYPES = [
  { value: 'Indefinite', label: 'Indefinite' },
  { value: 'Fixed', label: 'Fixed Term' },
  { value: 'FullTime', label: 'Full Time' },
  { value: 'PartTime', label: 'Part Time' },
  { value: 'Temporary', label: 'Temporary' },
  { value: 'Internship', label: 'Internship' },
] as const;

// Contract status options
export const CONTRACT_STATUSES = [
  { value: 'Active', label: 'Active' },
  { value: 'Expired', label: 'Expired' },
  { value: 'Terminated', label: 'Terminated' },
  { value: 'Pending', label: 'Pending' },
] as const;

// Paginated response data - matches backend PagedResult
export interface PagedResult<T> {
  items: T[];
  totalCount: number;
  pageNumber: number;
  pageSize: number;
  totalPages: number;
  hasPreviousPage: boolean;
  hasNextPage: boolean;
}
