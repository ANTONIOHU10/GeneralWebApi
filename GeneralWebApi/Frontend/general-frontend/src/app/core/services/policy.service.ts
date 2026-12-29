import { Injectable } from '@angular/core';
import { Observable } from 'rxjs';
import { BaseHttpService } from './base-http.service';
import {
  CompanyPolicy,
  PolicyRow,
  SavePolicy,
} from 'app/contracts/policies/policy.model';

/** The policies from which the assistant answers, only for admins */
@Injectable({
  providedIn: 'root',
})
export class PolicyService extends BaseHttpService {
  private readonly endpoint = '/policies';

  getAll(): Observable<PolicyRow[]> {
    return this.get<PolicyRow[]>(this.endpoint);
  }

  getOne(id: number): Observable<CompanyPolicy> {
    return this.get<CompanyPolicy>(`${this.endpoint}/${id}`);
  }

  /** @param id null for a new one */
  save(id: number | null, policy: SavePolicy): Observable<CompanyPolicy> {
    return id === null
      ? this.post<CompanyPolicy>(this.endpoint, policy)
      : this.put<CompanyPolicy>(`${this.endpoint}/${id}`, policy);
  }

  remove(id: number): Observable<unknown> {
    return this.delete<unknown>(`${this.endpoint}/${id}`);
  }
}
