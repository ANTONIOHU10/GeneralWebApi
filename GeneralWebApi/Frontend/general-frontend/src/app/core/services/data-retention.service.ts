import { Injectable } from '@angular/core';
import { Observable } from 'rxjs';
import { BaseHttpService } from './base-http.service';
import { PagedResult } from './audit-log.service';

/** CleanUp deletes what nobody needs any more, Anonymize everything that tells who it was */
export type DataRetentionStep = 'CleanUp' | 'Anonymize';

/** A former employee with data that can be deleted now */
export interface DataRetentionRow {
  employeeId: number;
  employeeName: string;
  employeeNumber: string;
  departmentName?: string | null;
  leftOn: string;
  step: DataRetentionStep;
  /** Why the data must stay for now */
  holdReason?: string | null;
}

@Injectable({
  providedIn: 'root',
})
export class DataRetentionService extends BaseHttpService {
  private readonly endpoint = '/data-retention';

  getDue(
    pageNumber: number,
    pageSize: number
  ): Observable<PagedResult<DataRetentionRow>> {
    return this.get<PagedResult<DataRetentionRow>>(this.endpoint, {
      pageNumber,
      pageSize,
    });
  }

  /** Cannot be undone. Refused if another step is due by now */
  cleanUp(
    employeeId: number,
    step: DataRetentionStep
  ): Observable<{ filesLeft: number }> {
    return this.post<{ filesLeft: number }>(
      `${this.endpoint}/${employeeId}/clean-up`,
      { step }
    );
  }

  /** Without a reason the hold ends */
  setHold(employeeId: number, reason: string | null): Observable<unknown> {
    return this.post(`${this.endpoint}/${employeeId}/hold`, { reason });
  }
}
