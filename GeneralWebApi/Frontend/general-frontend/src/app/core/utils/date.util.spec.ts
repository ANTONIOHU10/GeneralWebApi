import { asUtc, getDaysPast } from './date.util';

describe('asUtc', () => {
  it.each([
    ['2027-03-01T10:00:00', '2027-03-01T10:00:00Z'],
    ['2027-03-01T10:00:00.1234567', '2027-03-01T10:00:00.1234567Z'],
    ['2027-03-01T10:00:00Z', '2027-03-01T10:00:00Z'],
    ['2027-03-01T10:00:00+01:00', '2027-03-01T10:00:00+01:00'],
  ])('reads %s as %s', (value, expected) => {
    expect(asUtc(value)).toBe(expected);
  });
});

describe('getDaysPast', () => {
  afterEach(() => {
    vi.useRealTimers();
  });

  it('counts calendar days, not 24 hours', () => {
    vi.useFakeTimers({ now: new Date('2027-03-29T00:10:00') }); // the day after the change to summer time
    expect(getDaysPast('2027-03-29T00:00:00')).toBe(0);
    expect(getDaysPast('2027-03-28T23:59:00')).toBe(1);
    expect(getDaysPast('2027-03-27T00:00:00')).toBe(2);
    expect(getDaysPast('2027-03-31T00:00:00')).toBe(-2);
  });
});
