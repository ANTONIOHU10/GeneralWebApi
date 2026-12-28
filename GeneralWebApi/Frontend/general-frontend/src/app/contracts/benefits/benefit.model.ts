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
