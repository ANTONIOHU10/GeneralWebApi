import { getTicks } from './chart-scale';

describe('getTicks', () => {
  it.each([
    {
      values: [0, 87],
      fromZero: true,
      whole: true,
      ticks: [0, 25, 50, 75, 100],
    },
    { values: [0, 9], fromZero: true, whole: true, ticks: [0, 5, 10] },
    { values: [0, 2], fromZero: true, whole: true, ticks: [0, 1, 2] },
    {
      values: [0, 0.12],
      fromZero: true,
      whole: false,
      ticks: [0, 0.05, 0.1, 0.15],
    },
    // A line may start higher, so that small changes can be seen
    {
      values: [9620, 9700],
      fromZero: false,
      whole: true,
      ticks: [9620, 9640, 9660, 9680, 9700],
    },
    {
      values: [9620, 9700],
      fromZero: true,
      whole: true,
      ticks: [0, 2500, 5000, 7500, 10000],
    },
    { values: [], fromZero: true, whole: true, ticks: [0, 1] },
    { values: [0, 0], fromZero: true, whole: true, ticks: [0, 1] },
  ])('gives round steps for $values', ({ values, fromZero, whole, ticks }) => {
    expect(getTicks(values, { fromZero, whole })).toEqual(ticks);
  });

  it('leaves room when all values are the same', () => {
    const ticks = getTicks([40, 40], { fromZero: false, whole: true });
    expect(ticks[0]).toBeLessThanOrEqual(40);
    expect(ticks[ticks.length - 1]).toBeGreaterThan(40);
  });
});
