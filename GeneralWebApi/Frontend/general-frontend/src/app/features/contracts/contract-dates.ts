// Path: GeneralWebApi/Frontend/general-frontend/src/app/features/contracts/contract-dates.ts

// Days are text such as 2027-01-31. They are counted in UTC, where every day
// has 24 hours.
const DAY = 24 * 60 * 60 * 1000;

/** Today where the user is */
export function getToday(): string {
  const now = new Date();
  return toText(
    new Date(Date.UTC(now.getFullYear(), now.getMonth(), now.getDate()))
  );
}

export function addDays(day: string, days: number): string {
  return toText(new Date(toUtc(day).getTime() + days * DAY));
}

/** 31 January + 1 month is the last day of February */
export function addMonths(day: string, months: number): string {
  const date = toUtc(day);
  const dayOfMonth = date.getUTCDate();
  date.setUTCDate(1);
  date.setUTCMonth(date.getUTCMonth() + months + 1, 0);
  date.setUTCDate(Math.min(dayOfMonth, date.getUTCDate()));
  return toText(date);
}

export function getDaysBetween(from: string, to: string): number {
  return Math.round((toUtc(to).getTime() - toUtc(from).getTime()) / DAY);
}

function toUtc(day: string): Date {
  return new Date(`${day.split('T')[0]}T00:00:00Z`);
}

function toText(date: Date): string {
  return date.toISOString().split('T')[0];
}
