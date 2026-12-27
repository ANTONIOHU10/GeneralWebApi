// 后端返回的员工数据格式 - matches EmployeeDto
export interface BackendEmployee {
  id: number;
  firstName: string;
  lastName: string;
  employeeNumber: string;
  email: string;
  phoneNumber: string;
  departmentId?: number | null;
  departmentName?: string | null;
  positionId?: number | null;
  positionTitle?: string | null;
  managerId?: number | null;
  managerName?: string | null;
  hireDate: string;
  terminationDate?: string | null;
  employmentStatus: string;
  employmentType: string;
  isManager: boolean;
  workingHoursPerWeek?: number | null;
  currentSalary?: number | null;
  salaryCurrency?: string | null;
  lastSalaryIncreaseDate?: string | null;
  nextSalaryIncreaseDate?: string | null;
  contractEndDate?: string | null;
  contractType?: string | null;
  address: string;
  city: string;
  postalCode: string;
  country: string;
  emergencyContactName?: string;
  emergencyContactPhone?: string;
  emergencyContactRelation?: string;
  taxCode: string;
  personalDataHidden: boolean;
  createdAt: string;
  createdBy: string;
  updatedAt?: string | null;
  updatedBy?: string | null;
  isActive: boolean;
  version: number;
  sortOrder: number;
  remarks?: string | null;
  avatar?: string;
  anonymizedAt?: string | null;
}

// 前端使用的员工数据格式
export interface Employee {
  id: string;
  firstName: string;
  lastName: string;
  employeeNumber?: string;
  email: string;
  phone?: string;
  departmentId?: number | null;
  department?: string;
  positionId?: number | null;
  position?: string;
  managerId?: string | null;
  managerName?: string | null;
  hireDate?: string;
  terminationDate?: string | null;
  status: 'Active' | 'Inactive' | 'Terminated' | 'OnLeave';
  employmentType?: string;
  isManager?: boolean;
  workingHoursPerWeek?: number | null;
  salary?: number;
  salaryCurrency?: string;
  lastSalaryIncreaseDate?: string;
  nextSalaryIncreaseDate?: string;
  contractEndDate?: string;
  contractType?: string;
  avatar?: string;
  address?: {
    street: string;
    city: string;
    state: string;
    zipCode: string;
    country: string;
  };
  emergencyContact?: {
    name: string;
    phone: string;
    relation: string;
  };
  taxCode?: string;
  /** Salary, contract, address, emergency contact and tax code were left out for this user */
  personalDataHidden?: boolean;
  /** Nothing tells any more who this former employee was */
  anonymizedAt?: string | null;
  createdAt?: string;
  createdBy?: string;
  updatedAt?: string | null;
  updatedBy?: string | null;
  isActive?: boolean;
  version?: number;
  sortOrder?: number;
  remarks?: string | null;
  /** Only when saving: since when a different job, salary or status applies */
  effectiveDate?: string | null;
}

/** Job, pay and status from a day on, until the next change */
export interface EmploymentChange {
  id: number;
  effectiveDate: string | null; // Null for the values before the first change
  departmentName: string | null;
  positionTitle: string | null;
  managerName: string | null;
  employmentStatus: string;
  employmentType: string;
  salary: number | null;
  salaryCurrency: string | null;
}

// 分页响应数据
export interface PaginatedResponse<T> {
  items: T[];
  totalCount: number;
  pageNumber: number;
  pageSize: number;
  totalPages: number;
  hasPreviousPage: boolean;
  hasNextPage: boolean;
}

// Lightweight manager lookup DTO (for manager dropdowns)
export interface ManagerLookup {
  id: number;
  firstName: string;
  lastName: string;
  employeeNumber?: string | null;
}

// Employee hierarchy for organization chart
export interface EmployeeHierarchy {
  id: number;
  firstName: string;
  lastName: string;
  employeeNumber: string;
  email?: string;
  positionTitle?: string;
  departmentName?: string;
  avatar?: string;
  isManager: boolean;
  employmentStatus: string;
  fullName: string;
  directReportCount: number;
  topManagerId?: number | null; // Only of the requested employee
  manager?: EmployeeHierarchy | null; // With the whole team as subordinates
  subordinates: EmployeeHierarchy[];
}

export interface EmployeeCardData {
  employee: Employee;
  showActions?: boolean;
}

// Request DTO for creating employee - matches backend CreateEmployeeDto
export interface CreateEmployeeRequest {
  firstName: string;
  lastName: string;
  employeeNumber?: string; // Optional: if not provided, backend will generate
  email: string;
  phoneNumber?: string;
  departmentId?: number;
  positionId?: number;
  managerId?: number;
  hireDate: string; // ISO date string
  employmentStatus: string; // Required: e.g., "Active", "Inactive", "Terminated"
  employmentType: string; // Required: e.g., "FullTime", "PartTime"
  isManager?: boolean; // Whether the employee is a manager
  currentSalary?: number;
  salaryCurrency?: string;
  address?: string;
  city?: string;
  postalCode?: string;
  country?: string;
  emergencyContactName?: string;
  emergencyContactPhone?: string;
  emergencyContactRelation?: string;
  taxCode: string; // Required: Tax code (fiscal code) - database does not allow NULL
  avatar?: string; // Optional: Avatar URL for employee profile picture
}

// Request DTO for updating employee - matches backend UpdateEmployeeDto
// Note: Uses PascalCase to match backend DTO format
export interface UpdateEmployeeRequest {
  Id: number;
  FirstName: string;
  LastName: string;
  EmployeeNumber: string;
  Email: string;
  PhoneNumber: string;
  DepartmentId?: number | null;
  PositionId?: number | null;
  ManagerId?: number | null;
  HireDate: string; // ISO 8601 date string
  TerminationDate?: string | null; // ISO 8601 date string
  EmploymentStatus: string;
  EmploymentType: string;
  IsManager: boolean;
  CurrentSalary?: number | null;
  SalaryCurrency?: string | null;
  Address: string;
  City: string;
  PostalCode: string;
  Country: string;
  EmergencyContactName: string;
  EmergencyContactPhone: string;
  EmergencyContactRelation: string;
  TaxCode?: string; // Optional: if not provided, existing value is preserved
  Avatar?: string | null; // Optional: Avatar URL for employee profile picture
  EffectiveDate?: string | null; // 2027-01-31, today if null
}

// Figures about all employees - matches backend EmployeeStatisticsDto
export interface EmployeeStatistics {
  generatedAt: string;
  total: number;
  managers: number;
  departmentCount: number;
  averageTenureYears: number;
  statuses: NamedCount[];
  employmentTypes: NamedCount[];
  workingHours: NamedCount[];
  departments: NamedCount[]; // The largest ones
  positions: NamedCount[]; // The most frequent ones
  hiresByMonth: { year: number; month: number; count: number }[];
  recentHires: RecentHire[];
  personal: PersonalStatistics | null; // Null when the user may not see it
}

export interface NamedCount {
  name: string; // Empty when the employee has no value
  count: number;
}

export interface RecentHire {
  id: number;
  fullName: string;
  departmentName: string | null;
  positionTitle: string | null;
  hireDate: string;
}

export interface PersonalStatistics {
  cities: NamedCount[];
  countries: NamedCount[];
  contractTypes: NamedCount[];
  expiringContracts: number;
  salaries: SalaryStatistics[]; // One item per currency
}

export interface SalaryStatistics {
  currency: string;
  count: number;
  average: number;
  minimum: number;
  maximum: number;
  ranges: { from: number; to: number | null; count: number }[];
  departments: {
    name: string;
    count: number;
    average: number;
    minimum: number;
    maximum: number;
  }[];
}

export interface EmployeeImportIssue {
  /** Column of the file, named as the fields of the form */
  field: string;
  code: string;
  value?: string | null;
  limit?: number | null;
}

export interface EmployeeImportRow {
  /** Number of the row in Excel */
  row: number;
  firstName: string;
  lastName: string;
  email: string;
  department: string;
  position: string;
  manager: string;
  hireDate?: string | null;
  salary?: number | null;
  salaryCurrency?: string | null;
  /** Empty if the row can be imported */
  issues: EmployeeImportIssue[];
}

export interface EmployeeImportPreview {
  /** Why the file cannot be read */
  problem?: 'unreadable' | 'empty' | 'tooManyRows' | 'missingColumns' | null;
  missingColumns: string[];
  rows: EmployeeImportRow[];
}
