// Path: GeneralWebApi/Frontend/general-frontend/src/app/core/services/leave.service.ts
import { Injectable } from '@angular/core';
import { Observable } from 'rxjs';
import { BaseHttpService } from './base-http.service';
import {
  CreateLeaveRequest,
  LeaveRequest,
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
  getPending(): Observable<LeaveRequest[]> {
    return this.get<LeaveRequest[]>(`${this.endpoint}/pending`);
  }

  /** Approved leave that has not started: the same people can cancel it */
  getUpcoming(): Observable<LeaveRequest[]> {
    return this.get<LeaveRequest[]>(`${this.endpoint}/upcoming`);
  }

  create(request: CreateLeaveRequest): Observable<LeaveRequest> {
    return this.post<LeaveRequest>(this.endpoint, request);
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
