/** Paid once, the same every month, or a number of pieces in a month */
export type BenefitKind = 'OneTime' | 'Monthly' | 'Units';

export interface BenefitType {
  id: number;
  name: string;
  /** Only for the types that come with the application, see getBenefitName */
  key: string | null;
  kind: BenefitKind;
  isActive: boolean;
  /** Employees have it, so it can only be deactivated */
  isUsed: boolean;
}

export interface EmployeeBenefit {
  id: number;
  employeeId: number;
  benefitTypeId: number;
  typeName: string;
  typeKey: string | null;
  kind: BenefitKind;
  /** The whole amount, the amount of a month, or that of one piece */
  amount: number;
  quantity: number | null;
  currency: string;
  startDate: string;
  endDate: string | null;
  note: string | null;
  version: number;
}

export type SaveEmployeeBenefit = Pick<
  EmployeeBenefit,
  | 'employeeId'
  | 'benefitTypeId'
  | 'amount'
  | 'quantity'
  | 'startDate'
  | 'endDate'
  | 'note'
  | 'version'
>;

/** Who can get a benefit, to give it to many at once */
export interface BenefitBatchPreview {
  /** More than can be saved at once: there are no employees then */
  tooMany: boolean;
  lastAmount: number | null;
  employees: BenefitBatchCandidate[];
}

export interface BenefitBatchCandidate {
  employeeId: number;
  employeeName: string;
  departmentName: string | null;
  currency: string;
  /** The days on which they work are not known */
  isPartTime: boolean;
  /** In the same month or period */
  alreadyGiven: boolean;
  /** Only for pieces, of the month; leave counts only on working days */
  workingDays: number;
  leaveDays: number;
}

export interface SaveBenefitBatch {
  benefitTypeId: number;
  startDate: string;
  endDate: string | null;
  note: string | null;
  employees: {
    employeeId: number;
    amount: number;
    quantity: number | null;
    /** What the preview said, so that nobody gets something twice by mistake */
    alreadyGiven: boolean;
  }[];
}
