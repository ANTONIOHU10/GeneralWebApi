import { BenefitBatchCandidate } from 'app/contracts/benefits/benefit.model';
import { checkRows, toBatch, toRows } from './batch-values';

const employee = (
  employeeId: number,
  values: Partial<BenefitBatchCandidate> = {}
): BenefitBatchCandidate => ({
  employeeId,
  employeeName: `Employee ${employeeId}`,
  departmentName: null,
  currency: 'EUR',
  isPartTime: false,
  alreadyGiven: false,
  workingDays: 20,
  leaveDays: 0,
  ...values,
});

describe('rows of a batch', () => {
  it('begin with the estimate and without those who have it', () => {
    const rows = toRows(
      [
        employee(1, { leaveDays: 3 }),
        employee(2, { alreadyGiven: true }),
        employee(3, { leaveDays: 20 }),
      ],
      'Units'
    );
    expect(rows.map(r => [r.quantity, r.selected])).toEqual([
      ['17', true],
      ['20', false],
      ['0', false],
    ]);
  });

  it('need no number for other kinds', () => {
    const rows = toRows([employee(1, { workingDays: 0 })], 'OneTime');
    expect(rows[0]).toMatchObject({ selected: true, quantity: '' });
  });
});

describe('check of a batch', () => {
  it('adds up each currency on its own, without lost cents', () => {
    const rows = toRows(
      [employee(1), employee(2), employee(3, { currency: 'USD' })],
      'Units'
    );
    rows[1].amount = '0.1';
    rows[1].quantity = '3';
    expect(checkRows(rows, 'Units', '8.29')).toEqual({
      count: 3,
      wrong: new Set(),
      totals: [
        { currency: 'EUR', amount: 166.1 },
        { currency: 'USD', amount: 165.8 },
      ],
    });
  });

  it('finds wrong values only of the chosen ones', () => {
    const rows = toRows(
      [employee(1), employee(2), employee(3), employee(4)],
      'Units'
    );
    rows[0].quantity = '1.5';
    rows[1].amount = '';
    rows[2].quantity = '';
    rows[2].selected = false;
    expect([...checkRows(rows, 'Units', '8').wrong]).toEqual([1, 2]);
    expect(checkRows(rows, 'Units', '').wrong.size).toBe(3);
  });
});

describe('a batch to save', () => {
  const values = {
    typeId: 4,
    startDate: '2026-06-01',
    endDate: '2026-07-01',
    amount: '8',
    note: ' ',
  };

  it('has only the chosen ones and what the preview said', () => {
    const rows = toRows(
      [employee(1), employee(2, { alreadyGiven: true }), employee(3)],
      'Units'
    );
    rows[0].amount = '9.5';
    rows[1].selected = true;
    rows[2].selected = false;
    expect(toBatch(rows, 'Units', values)).toEqual({
      benefitTypeId: 4,
      startDate: '2026-06-01',
      endDate: null,
      note: null,
      employees: [
        { employeeId: 1, amount: 9.5, quantity: 20, alreadyGiven: false },
        { employeeId: 2, amount: 8, quantity: 20, alreadyGiven: true },
      ],
    });
  });

  it('keeps the end only for a monthly benefit', () => {
    const rows = toRows([employee(1)], 'Monthly');
    const batch = toBatch(rows, 'Monthly', values);
    expect(batch.endDate).toBe('2026-07-01');
    expect(batch.employees[0].quantity).toBeNull();
  });
});
