import { addDays, addMonths, getDaysBetween, getToday } from './contract-dates';

describe('contract dates', () => {
  afterEach(() => {
    vi.useRealTimers();
  });

  it.each([
    ['2027-01-15', 1, '2027-02-15'],
    ['2027-01-31', 1, '2027-02-28'],
    ['2028-01-31', 1, '2028-02-29'], // leap year
    ['2027-03-31', 1, '2027-04-30'],
    ['2027-11-30', 3, '2028-02-29'],
    ['2027-01-31', 12, '2028-01-31'],
    ['2027-03-31', -1, '2027-02-28'],
  ])('%s and %i months are %s', (day, months, expected) => {
    expect(addMonths(day, months)).toBe(expected);
  });

  it('counts days across the change to summer time', () => {
    expect(addDays('2027-03-27', 2)).toBe('2027-03-29');
    expect(getDaysBetween('2027-03-27', '2027-03-29')).toBe(2);
    expect(getDaysBetween('2027-10-30', '2027-11-01')).toBe(2);
  });

  it('accepts a day with a time, as the API sends it', () => {
    expect(addDays('2027-12-31T00:00:00', 1)).toBe('2028-01-01');
  });

  it('takes today from the clock of the user, not from UTC', () => {
    vi.useFakeTimers({ now: new Date('2027-05-31T22:30:00Z') });
    expect(getToday()).toBe('2027-06-01'); // 00:30 in Rome
  });
});
