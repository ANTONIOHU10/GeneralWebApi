// Path: GeneralWebApi/Frontend/general-frontend/src/app/features/positions/position-text.ts
import { LocaleService } from '@core/services/locale.service';
import { Position } from 'app/contracts/positions/position.model';

export function getRoleTypeLabelKey(isManagement: boolean): string {
  return isManagement
    ? 'positions.roleTypes.management'
    : 'positions.roleTypes.individual';
}

export function getSalaryRange(
  { minSalary, maxSalary }: Position,
  localeService: LocaleService
): string {
  if (!minSalary && !maxSalary) return '—';
  if (!maxSalary) return `≥ ${localeService.formatAmount(minSalary!)}`;
  if (!minSalary) return `≤ ${localeService.formatAmount(maxSalary)}`;
  return `${localeService.formatAmount(minSalary)} – ${localeService.formatNumber(maxSalary, { maximumFractionDigits: 0 })}`;
}
