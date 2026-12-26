/**
 * The backend stores points in time in UTC but sends them without a zone,
 * which the browser would read as local time. Dates that have a zone stay as
 * they are. Not for days without a time, such as the start of a contract.
 */
export function asUtc(value: string): string {
  return /(Z|[+-]\d{2}:?\d{2})$/i.test(value) ? value : `${value}Z`;
}

/**
 * Calendar days between a day and today: 2 = two days ago, -2 = in two days
 */
export function getDaysPast(day: string): number {
  const midnight = (date: Date) =>
    Date.UTC(date.getFullYear(), date.getMonth(), date.getDate());
  return (
    (midnight(new Date()) - midnight(new Date(day))) / (1000 * 60 * 60 * 24)
  );
}
