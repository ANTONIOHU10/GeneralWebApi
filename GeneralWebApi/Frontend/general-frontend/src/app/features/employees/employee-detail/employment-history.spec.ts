import { EmploymentChange } from 'app/contracts/employees/employee.model';
import { toPeriods } from './employment-history';

const change = (values: Partial<EmploymentChange>): EmploymentChange =>
  ({
    effectiveDate: null,
    positionTitle: 'Developer',
    departmentName: 'IT',
    managerName: 'Anna',
    salary: 2000,
    salaryCurrency: 'EUR',
    employmentStatus: 'Active',
    employmentType: 'FullTime',
    ...values,
  }) as EmploymentChange;

describe('toPeriods', () => {
  it('shows the latest first and ends each period the day before the next', () => {
    const periods = toPeriods([
      change({}),
      change({ effectiveDate: '2027-03-01', salary: 2500 }),
      change({ effectiveDate: '2028-01-01', salary: 2500, managerName: 'Ugo' }),
    ]);
    expect(periods.map(p => [p.effectiveDate, p.until])).toEqual([
      ['2028-01-01', null],
      ['2027-03-01', '2027-12-31'],
      [null, '2027-02-28'],
    ]);
    expect(periods.map(p => p.changed)).toEqual([
      { job: false, managerName: true, pay: false, employmentStatus: false },
      { job: false, managerName: false, pay: true, employmentStatus: false },
      { job: false, managerName: false, pay: false, employmentStatus: false },
    ]);
  });

  it('keeps only the last of several changes on one day', () => {
    const periods = toPeriods([
      change({}),
      change({ effectiveDate: '2027-03-01', salary: 25000 }), // a mistake
      change({ effectiveDate: '2027-03-01', salary: 2500 }),
    ]);
    expect(periods.map(p => p.salary)).toEqual([2500, 2000]);
  });
});
