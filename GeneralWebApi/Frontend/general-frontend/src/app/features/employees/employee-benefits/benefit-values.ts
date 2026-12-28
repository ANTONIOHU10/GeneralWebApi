// Path: GeneralWebApi/Frontend/general-frontend/src/app/features/employees/employee-benefits/benefit-values.ts
import { Translator } from '../../../Shared/utils/translator';
import {
  BenefitKind,
  EmployeeBenefit,
  SaveEmployeeBenefit,
} from 'app/contracts/benefits/benefit.model';

export const BENEFIT_KINDS: BenefitKind[] = ['OneTime', 'Monthly', 'Units'];

/** The types that come with the application have a name in every language */
const TRANSLATED = ['Bonus', 'PerformanceBonus', 'Allowance', 'MealVouchers'];

export const getBenefitName = (
  t: Translator,
  key: string | null,
  name: string
): string =>
  key && TRANSLATED.includes(key) ? t(`benefits.names.${key}`) : name;

/** What is typed: numbers are text until they are saved */
export interface BenefitDraft {
  typeId: number | null;
  amount: string;
  quantity: string;
  startDate: string;
  endDate: string;
  note: string;
}

export type BenefitField =
  | 'typeId'
  | 'amount'
  | 'quantity'
  | 'startDate'
  | 'endDate';

export const toDraft = (benefit?: EmployeeBenefit): BenefitDraft => ({
  typeId: benefit?.benefitTypeId ?? null,
  amount: benefit ? String(benefit.amount) : '',
  quantity: benefit?.quantity ? String(benefit.quantity) : '',
  startDate: benefit?.startDate ?? '',
  endDate: benefit?.endDate ?? '',
  note: benefit?.note ?? '',
});

/** The key of an error for each wrong field, with the same limits as the API */
export function checkDraft(
  draft: BenefitDraft,
  kind: BenefitKind | undefined
): Partial<Record<BenefitField, string>> {
  const errors: Partial<Record<BenefitField, string>> = {};
  const amount = Number(draft.amount);
  const quantity = Number(draft.quantity);
  if (!kind) errors.typeId = 'benefits.errors.type';
  // Less than a cent is nothing
  if (!(amount >= 0.01 && amount <= 1_000_000)) {
    errors.amount = 'benefits.errors.amount';
  }
  if (
    kind === 'Units' &&
    !(Number.isInteger(quantity) && quantity >= 1 && quantity <= 1000)
  ) {
    errors.quantity = 'benefits.errors.quantity';
  }
  if (!draft.startDate) errors.startDate = 'benefits.errors.day';
  if (kind === 'Monthly' && draft.endDate && draft.endDate < draft.startDate) {
    errors.endDate = 'benefits.errors.end';
  }
  return errors;
}

/** Without what the kind does not have, also if it was typed before the type changed */
export const toBenefit = (
  draft: BenefitDraft,
  kind: BenefitKind,
  employeeId: number,
  version = 0
): SaveEmployeeBenefit => ({
  employeeId,
  benefitTypeId: draft.typeId!,
  amount: Number(draft.amount),
  quantity: kind === 'Units' ? Number(draft.quantity) : null,
  startDate: draft.startDate,
  endDate: (kind === 'Monthly' && draft.endDate) || null,
  note: draft.note.trim() || null,
  version,
});
