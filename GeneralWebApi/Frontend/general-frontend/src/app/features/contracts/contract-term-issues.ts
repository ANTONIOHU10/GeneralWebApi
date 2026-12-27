// Path: GeneralWebApi/Frontend/general-frontend/src/app/features/contracts/contract-term-issues.ts
import { inject } from '@angular/core';
import { LocaleService } from '@core/services/locale.service';
import { ContractTermIssue } from 'app/contracts/contracts/contract.model';
import { createTranslator } from '../../Shared/utils/translator';

/**
 * Text of what the law has against the terms of a contract. Create it in a
 * field of a component.
 */
export function createIssueText(): (issue: ContractTermIssue) => string {
  const t = createTranslator();
  const localeService = inject(LocaleService);
  return ({ code, values }) => {
    const { unit, date } = values;
    return t(`contracts.issues.${code}`, {
      ...values,
      ...(unit && { unit: t(`contracts.form.units.${unit}`) }),
      ...(date && { date: localeService.formatDay(date) }),
    });
  };
}

/** For the message of a dialog, which is HTML */
export function toHtmlList(texts: string[]): string {
  return `<ul>${texts.map(text => `<li>${text}</li>`).join('')}</ul>`;
}
