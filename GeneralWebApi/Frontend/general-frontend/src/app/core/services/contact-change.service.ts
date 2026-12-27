import { Injectable } from '@angular/core';
import { Observable } from 'rxjs';
import { BaseHttpService } from './base-http.service';

export interface ContactDetails {
  phoneNumber?: string | null;
  address?: string | null;
  city?: string | null;
  postalCode?: string | null;
  country?: string | null;
}

export type ContactChangeStatus =
  | 'Pending'
  | 'Approved'
  | 'Rejected'
  | 'Withdrawn';

export interface ContactChange {
  id: number;
  status: ContactChangeStatus;
  createdAt: string;
  decidedAt?: string | null;
  rejectionReason?: string | null;
  /** Null for what stays as it is */
  requested: ContactDetails;
}

export interface MyContactChanges {
  /** False if the account is not linked to an employee */
  hasEmployee: boolean;
  current: ContactDetails;
  requests: ContactChange[];
}

export interface PendingContactChange extends ContactChange {
  employeeId: number;
  employeeName: string;
  departmentName?: string | null;
  current: ContactDetails;
}

@Injectable({
  providedIn: 'root',
})
export class ContactChangeService extends BaseHttpService {
  private readonly endpoint = '/contact-changes';

  getMine(): Observable<MyContactChanges> {
    return this.get<MyContactChanges>(`${this.endpoint}/mine`);
  }

  /** Those of others that an admin or manager can decide on */
  getPending(): Observable<PendingContactChange[]> {
    return this.get<PendingContactChange[]>(`${this.endpoint}/pending`);
  }

  /** @param wanted all details as they should be */
  create(wanted: ContactDetails): Observable<unknown> {
    return this.post(this.endpoint, wanted);
  }

  withdraw(id: number): Observable<unknown> {
    return this.put(`${this.endpoint}/${id}/withdraw`, {});
  }

  approve(id: number): Observable<unknown> {
    return this.put(`${this.endpoint}/${id}/approve`, {});
  }

  reject(id: number, reason: string): Observable<unknown> {
    return this.put(`${this.endpoint}/${id}/reject`, { reason });
  }
}
