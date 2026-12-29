// Path: GeneralWebApi/Frontend/general-frontend/src/app/features/leave/leave-period.ts
import { LocaleService } from '@core/services/locale.service';
import { Holiday, LeaveRequest } from 'app/contracts/leave/leave.model';
import { Translator } from '../../Shared/utils/translator';

/** With a time, a day is read in the local time zone and not in UTC */
const toLocalDay = (day: string) => new Date(`${day.slice(0, 10)}T00:00:00`);

/** 1 Mar 2027 – 5 Mar 2027, or only one day or half of it */
export function formatPeriod(
  {
    startDate,
    endDate,
    dayPart,
  }: Pick<LeaveRequest, 'startDate' | 'endDate' | 'dayPart'>,
  localeService: LocaleService,
  t: Translator
): string {
  const start = localeService.formatDay(toLocalDay(startDate));
  if (dayPart) return `${start}, ${t(`leave.dayParts.${dayPart}`)}`;
  return startDate === endDate
    ? start
    : `${start} – ${localeService.formatDay(toLocalDay(endDate))}`;
}

/** Friday, 8 January 2027: to check a day that somebody else has written */
export function formatFullDay(
  day: string,
  localeService: LocaleService
): string {
  return localeService.formatDay(toLocalDay(day), 'long', 'long');
}

/** Holidays in a period that are not on a weekend */
export function getHolidays(
  startDate: string,
  endDate: string,
  holidays: Holiday[]
): Holiday[] {
  return holidays.filter(
    ({ date }) =>
      date >= startDate &&
      date <= endDate &&
      toLocalDay(date).getDay() % 6 !== 0
  );
}

export function getHolidayName({ key, name }: Holiday, t: Translator): string {
  return key ? t(`leave.holidays.${key}`) : (name ?? '');
}

/** Days from Monday to Friday without holidays, counted like the API does */
export function countWorkingDays(
  startDate: string,
  endDate: string,
  holidays: Holiday[]
): number {
  const end = toLocalDay(endDate);
  let count = 0;
  for (
    const day = toLocalDay(startDate);
    day <= end;
    day.setDate(day.getDate() + 1)
  ) {
    if (day.getDay() % 6 !== 0) count++;
  }
  return count - getHolidays(startDate, endDate, holidays).length;
}
