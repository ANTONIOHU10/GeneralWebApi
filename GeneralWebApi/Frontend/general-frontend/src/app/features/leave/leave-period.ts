// Path: GeneralWebApi/Frontend/general-frontend/src/app/features/leave/leave-period.ts
import { LocaleService } from '@core/services/locale.service';
import { LeaveRequest } from 'app/contracts/leave/leave.model';

/** With a time, a day is read in the local time zone and not in UTC */
const toLocalDay = (day: string) => new Date(`${day.slice(0, 10)}T00:00:00`);

/** 1 Mar 2027 – 5 Mar 2027, or only one day */
export function formatPeriod(
  { startDate, endDate }: Pick<LeaveRequest, 'startDate' | 'endDate'>,
  localeService: LocaleService
): string {
  const start = localeService.formatDay(toLocalDay(startDate));
  return startDate === endDate
    ? start
    : `${start} – ${localeService.formatDay(toLocalDay(endDate))}`;
}

/** Days from Monday to Friday, counted like the API does */
export function countWorkingDays(startDate: string, endDate: string): number {
  const end = toLocalDay(endDate);
  let count = 0;
  for (
    const day = toLocalDay(startDate);
    day <= end;
    day.setDate(day.getDate() + 1)
  ) {
    if (day.getDay() % 6 !== 0) count++;
  }
  return count;
}
