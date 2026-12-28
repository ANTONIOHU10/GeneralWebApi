// Path: GeneralWebApi/Frontend/general-frontend/src/app/features/statistics/chart-scale.ts

/**
 * Round values for an axis that covers all values with about four steps
 * @param fromZero Bars and areas need it; lines may start higher to show small changes
 * @param whole No steps such as 2.5 for things that are counted
 */
export function getTicks(
  values: number[],
  { fromZero, whole }: { fromZero: boolean; whole: boolean }
): number[] {
  let min = values.length ? Math.min(...values) : 0;
  let max = values.length ? Math.max(...values) : 0;
  if (fromZero || min < (max - min) * 1.5) min = 0;
  // All the same: a line in the middle
  if (max <= min) {
    const room = max ? Math.abs(max) * 0.1 : 1;
    max += whole ? Math.max(1, Math.round(room)) : room;
  }

  const raw = (max - min) / 4;
  const power = Math.pow(10, Math.floor(Math.log10(raw)));
  let step = [1, 2, 2.5, 5, 10]
    .map(factor => factor * power)
    .find(size => size >= raw * (1 - 1e-9) && (!whole || size % 1 === 0));
  step ??= 1; // Less than one per step, and nothing between whole numbers

  const first = Math.floor(min / step + 1e-9);
  const last = Math.ceil(max / step - 1e-9);
  return Array.from({ length: last - first + 1 }, (_, i) =>
    // Without the rest of the binary numbers: 0.30000000000000004
    Number(((first + i) * step!).toPrecision(12))
  );
}
