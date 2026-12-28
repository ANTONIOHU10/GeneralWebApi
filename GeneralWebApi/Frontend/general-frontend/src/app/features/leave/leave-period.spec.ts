import { Holiday } from 'app/contracts/leave/leave.model';
import { countWorkingDays, getHolidays } from './leave-period';

const holiday = (date: string): Holiday => ({ date, name: date }) as Holiday;

describe('countWorkingDays', () => {
  // The same cases as CountWorkingDays_SkipsWeekends of the API
  it.each([
    ['one Monday', '2027-03-01', '2027-03-01', 1],
    ['Monday to Friday', '2027-03-01', '2027-03-05', 5],
    ['Friday to Monday', '2027-03-05', '2027-03-08', 2],
    ['a weekend', '2027-03-06', '2027-03-07', 0],
    ['two weeks', '2027-03-01', '2027-03-14', 10],
    ['the start of summer time', '2027-03-26', '2027-03-29', 2],
    ['the end of summer time', '2027-10-29', '2027-11-01', 2],
    ['over New Year', '2026-12-31', '2027-01-04', 3],
  ])('counts %s', (_name, start, end, expected) => {
    expect(countWorkingDays(start, end, [])).toBe(expected);
  });

  it('leaves out holidays, but not twice when they are on a weekend', () => {
    const holidays = [
      holiday('2027-12-08'), // Wednesday
      holiday('2027-12-25'), // Saturday
      holiday('2027-12-26'), // Sunday
    ];
    expect(countWorkingDays('2027-12-06', '2027-12-10', holidays)).toBe(4);
    expect(countWorkingDays('2027-12-20', '2027-12-26', holidays)).toBe(5);
  });

  it('is 0 when the end is before the start', () => {
    expect(countWorkingDays('2027-03-05', '2027-03-01', [])).toBe(0);
  });
});

describe('getHolidays', () => {
  it('includes the first and the last day of the period', () => {
    const days = ['2027-03-01', '2027-03-03', '2027-03-05', '2027-03-08'];
    expect(
      getHolidays('2027-03-01', '2027-03-05', days.map(holiday)).map(
        ({ date }) => date
      )
    ).toEqual(['2027-03-01', '2027-03-03', '2027-03-05']);
  });
});
