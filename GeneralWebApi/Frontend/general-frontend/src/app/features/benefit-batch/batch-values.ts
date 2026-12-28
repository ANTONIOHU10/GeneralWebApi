// Path: GeneralWebApi/Frontend/general-frontend/src/app/features/benefit-batch/batch-values.ts
import {
  BenefitBatchCandidate,
  BenefitKind,
  SaveBenefitBatch,
} from 'app/contracts/benefits/benefit.model';

/** Numbers are text until they are saved */
export interface BatchRow {
  employee: BenefitBatchCandidate;
  selected: boolean;
  /** null: the same as for everybody */
  amount: string | null;
  quantity: string;
}

/** Working days without those with leave: only an estimate, because nobody records presences */
export const estimate = (employee: BenefitBatchCandidate): number =>
  Math.max(employee.workingDays - employee.leaveDays, 0);

/** Who has the benefit already, or would get no voucher, is left out until somebody chooses otherwise */
export const toRows = (
  employees: BenefitBatchCandidate[],
  kind: BenefitKind
): BatchRow[] =>
  employees.map(employee => ({
    employee,
    selected:
      !employee.alreadyGiven && (kind !== 'Units' || estimate(employee) > 0),
    amount: null,
    quantity: kind === 'Units' ? String(estimate(employee)) : '',
  }));

export interface BatchCheck {
  count: number;
  /** Of the chosen employees, with a wrong amount or number */
  wrong: Set<number>;
  /** Salaries are in different currencies, which cannot be added up */
  totals: { currency: string; amount: number }[];
}

/** With the same limits as the API */
export function checkRows(
  rows: BatchRow[],
  kind: BenefitKind,
  commonAmount: string
): BatchCheck {
  const wrong = new Set<number>();
  const totals = new Map<string, number>();
  const chosen = rows.filter(({ selected }) => selected);
  for (const row of chosen) {
    const { employeeId, currency } = row.employee;
    const amount = Number(row.amount ?? commonAmount);
    const quantity = kind === 'Units' ? Number(row.quantity) : 1;
    if (
      !(amount >= 0.01 && amount <= 1_000_000) ||
      !(Number.isInteger(quantity) && quantity >= 1 && quantity <= 1000)
    ) {
      wrong.add(employeeId);
      continue;
    }
    const cents = Math.round(amount * 100) * quantity;
    totals.set(currency, (totals.get(currency) ?? 0) + cents);
  }
  return {
    count: chosen.length,
    wrong,
    totals: [...totals].map(([currency, cents]) => ({
      currency,
      amount: cents / 100,
    })),
  };
}

export const toBatch = (
  rows: BatchRow[],
  kind: BenefitKind,
  values: {
    typeId: number;
    startDate: string;
    endDate: string;
    amount: string;
    note: string;
  }
): SaveBenefitBatch => ({
  benefitTypeId: values.typeId,
  startDate: values.startDate,
  endDate: (kind === 'Monthly' && values.endDate) || null,
  note: values.note.trim() || null,
  employees: rows
    .filter(({ selected }) => selected)
    .map(({ employee, amount, quantity }) => ({
      employeeId: employee.employeeId,
      amount: Number(amount ?? values.amount),
      quantity: kind === 'Units' ? Number(quantity) : null,
      alreadyGiven: employee.alreadyGiven,
    })),
});
