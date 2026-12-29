// Path: GeneralWebApi/Frontend/general-frontend/src/app/core/services/leave.service.ts
import { Injectable } from '@angular/core';
import { Observable } from 'rxjs';
import { BaseHttpService } from './base-http.service';
import { PagedResult } from './audit-log.service';
import {
  CreateLeaveRequest,
  LeaveBalance,
  LeaveListQuery,
  LeaveRequest,
  LeaveSearch,
  LeaveSearchRow,
  MyLeave,
} from 'app/contracts/leave/leave.model';

@Injectable({
  providedIn: 'root',
})
export class LeaveService extends BaseHttpService {
  private readonly endpoint = '/leave-requests';

  getMine(): Observable<MyLeave> {
    return this.get<MyLeave>(`${this.endpoint}/mine`);
  }

  /** Requests that wait for a decision of the current user */
  getPending(query: LeaveListQuery): Observable<PagedResult<LeaveRequest>> {
    return this.get<PagedResult<LeaveRequest>>(
      `${this.endpoint}/pending`,
      query as unknown as Record<string, unknown>
    );
  }

  /** Approved leave that has not started: the same people can cancel it */
  getUpcoming(query: LeaveListQuery): Observable<PagedResult<LeaveRequest>> {
    return this.get<PagedResult<LeaveRequest>>(
      `${this.endpoint}/upcoming`,
      query as unknown as Record<string, unknown>
    );
  }

  /** Leave of the direct reports, or of everybody for an admin */
  search(search: LeaveSearch): Observable<PagedResult<LeaveSearchRow>> {
    return this.get<PagedResult<LeaveSearchRow>>(
      `${this.endpoint}/search`,
      search as unknown as Record<string, unknown>
    );
  }

  /** Empty unless the user is the employee, the direct manager or an admin */
  getBalances(employeeId: number): Observable<LeaveBalance[]> {
    return this.get<LeaveBalance[]>(`${this.endpoint}/balances/${employeeId}`);
  }

  create(request: CreateLeaveRequest): Observable<LeaveRequest> {
    return this.post<LeaveRequest>(this.endpoint, request);
  }

  /** Requests what the assistant has prepared, exactly as it was shown */
  confirmProposal(id: string): Observable<LeaveRequest> {
    return this.post<LeaveRequest>(`${this.endpoint}/assistant/${id}`, {});
  }

  /** Withdraws a request that the assistant has shown: the audit log sees the difference */
  withdrawFromAssistant(id: number): Observable<LeaveRequest> {
    return this.put<LeaveRequest>(
      `${this.endpoint}/${id}/withdraw/assistant`,
      {}
    );
  }

  withdraw(id: number): Observable<LeaveRequest> {
    return this.put<LeaveRequest>(`${this.endpoint}/${id}/withdraw`, {});
  }

  approve(id: number): Observable<LeaveRequest> {
    return this.put<LeaveRequest>(`${this.endpoint}/${id}/approve`, {});
  }

  reject(id: number, reason: string): Observable<LeaveRequest> {
    return this.put<LeaveRequest>(`${this.endpoint}/${id}/reject`, { reason });
  }

  cancel(id: number): Observable<LeaveRequest> {
    return this.put<LeaveRequest>(`${this.endpoint}/${id}/cancel`, {});
  }
}
