import { Injectable } from '@angular/core';
import { Observable } from 'rxjs';
import { BaseHttpService } from './base-http.service';

export interface CompanyHoliday {
  /** 12-07 for every year, or 2027-12-24 for one */
  day: string;
  name: string;
}

/** Rules of the company that an admin can change */
export interface CompanySettings {
  annualLeaveDays: number;
  companyHolidays: CompanyHoliday[];
  /** Last day for a fixed-term reason agreed only between the two sides */
  ownReasonsUntil: string;
  cleanUpAfterDays: number;
  anonymizeAfterYears: number;
  /** Estimate of what the company pays on top of the salaries */
  contributionPercent: number;
  /** Sent back with a change, so that nobody overwrites the change of someone else */
  version: string;
}

@Injectable({
  providedIn: 'root',
})
export class CompanySettingsService extends BaseHttpService {
  private readonly endpoint = '/company-settings';

  getSettings(): Observable<CompanySettings> {
    return this.get<CompanySettings>(this.endpoint);
  }

  update(settings: CompanySettings): Observable<CompanySettings> {
    return this.put<CompanySettings>(this.endpoint, settings);
  }
}
