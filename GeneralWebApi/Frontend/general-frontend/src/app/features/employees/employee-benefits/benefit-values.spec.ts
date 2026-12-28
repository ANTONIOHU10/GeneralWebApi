import {
  BenefitDraft,
  checkDraft,
  getBenefitName,
  toBenefit,
} from './benefit-values';

const draft = (change: Partial<BenefitDraft> = {}): BenefitDraft => ({
  typeId: 1,
  amount: '100',
  quantity: '',
  startDate: '2026-05-01',
  endDate: '',
  note: '',
  ...change,
});

describe('checkDraft', () => {
  it('accepts what each kind needs', () => {
    expect(checkDraft(draft(), 'OneTime')).toEqual({});
    expect(checkDraft(draft({ endDate: '2026-05-01' }), 'Monthly')).toEqual({});
    expect(checkDraft(draft({ quantity: '20' }), 'Units')).toEqual({});
  });

  it('names every wrong field', () => {
    const empty = draft({ amount: '', startDate: '' });
    expect(Object.keys(checkDraft(empty, undefined)).sort()).toEqual([
      'amount',
      'startDate',
      'typeId',
    ]);
  });

  it.each(['', '0', '0.004', '-1', '1000001', 'abc'])(
    'refuses the amount "%s"',
    amount => {
      expect(checkDraft(draft({ amount }), 'OneTime').amount).toBeTruthy();
    }
  );

  it.each(['', '0', '1.5', '1001'])('refuses the number "%s"', quantity => {
    expect(checkDraft(draft({ quantity }), 'Units').quantity).toBeTruthy();
  });

  it('checks the end only for a monthly benefit', () => {
    const wrong = draft({ endDate: '2026-04-30' });
    expect(checkDraft(wrong, 'Monthly').endDate).toBeTruthy();
    expect(checkDraft(wrong, 'OneTime')).toEqual({});
  });
});

describe('toBenefit', () => {
  it('leaves out what was typed for another kind', () => {
    const typed = draft({ quantity: '3', endDate: '2026-06-01', note: ' ' });
    expect(toBenefit(typed, 'OneTime', 5)).toEqual({
      employeeId: 5,
      benefitTypeId: 1,
      amount: 100,
      quantity: null,
      startDate: '2026-05-01',
      endDate: null,
      note: null,
      version: 0,
    });
    expect(toBenefit(typed, 'Units', 5).quantity).toBe(3);
    expect(toBenefit(typed, 'Monthly', 5).endDate).toBe('2026-06-01');
  });
});

it('translates only the names that come with the application', () => {
  const t = (key: string) => key;
  expect(getBenefitName(t, 'Bonus', 'Bonus')).toBe('benefits.names.Bonus');
  expect(getBenefitName(t, null, 'Bonus')).toBe('Bonus');
  expect(getBenefitName(t, 'Gym', 'Gym')).toBe('Gym');
});
