// Path: GeneralWebApi/Frontend/general-frontend/src/app/features/employees/employee-detail/employment-history.ts
import { EmploymentChange } from 'app/contracts/employees/employee.model';
import { addDays } from '../../contracts/contract-dates';

type Field = 'job' | 'managerName' | 'pay' | 'employmentStatus';

/** What applied to an employee between two days */
export interface EmploymentPeriod extends EmploymentChange {
  job: string;
  /** Null when the values are still valid */
  until: string | null;
  /** What is different from the period before */
  changed: Partial<Record<Field, boolean>>;
}

/**
 * @param changes oldest first
 * @returns the periods, latest first
 */
export function toPeriods(changes: EmploymentChange[]): EmploymentPeriod[] {
  // Of several changes on one day the last one counts, the others were corrected
  return changes
    .filter(
      (change, i) => change.effectiveDate !== changes[i + 1]?.effectiveDate
    )
    .map((change, i, all) => {
      const next = all[i + 1]?.effectiveDate;
      const before = all[i - 1];
      const isNew = (...keys: (keyof EmploymentChange)[]) =>
        !!before && keys.some(key => before[key] !== change[key]);
      return {
        ...change,
        job: [change.positionTitle, change.departmentName]
          .filter(Boolean)
          .join(' · '),
        until: next ? addDays(next, -1) : null,
        changed: {
          job: isNew('positionTitle', 'departmentName'),
          managerName: isNew('managerName'),
          pay: isNew('salary', 'salaryCurrency'),
          employmentStatus: isNew('employmentStatus', 'employmentType'),
        },
      };
    })
    .reverse();
}
