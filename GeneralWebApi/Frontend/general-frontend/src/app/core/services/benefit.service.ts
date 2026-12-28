import { Injectable } from '@angular/core';
import { Observable } from 'rxjs';
import { BaseHttpService } from './base-http.service';
import {
  BenefitBatchPreview,
  BenefitKind,
  BenefitType,
  EmployeeBenefit,
  SaveBenefitBatch,
  SaveEmployeeBenefit,
} from 'app/contracts/benefits/benefit.model';

/** Changes of the types return all of them */
@Injectable({
  providedIn: 'root',
})
export class BenefitService extends BaseHttpService {
  private readonly endpoint = '/benefits';

  getTypes(): Observable<BenefitType[]> {
    return this.get<BenefitType[]>(`${this.endpoint}/types`);
  }

  createType(name: string, kind: BenefitKind): Observable<BenefitType[]> {
    return this.post<BenefitType[]>(`${this.endpoint}/types`, { name, kind });
  }

  /** @param name null leaves it as it is */
  updateType(
    id: number,
    name: string | null,
    isActive: boolean
  ): Observable<BenefitType[]> {
    return this.put<BenefitType[]>(`${this.endpoint}/types/${id}`, {
      name,
      isActive,
    });
  }

  deleteType(id: number): Observable<BenefitType[]> {
    return this.delete<BenefitType[]>(`${this.endpoint}/types/${id}`);
  }

  /** Latest first */
  getByEmployee(employeeId: string): Observable<EmployeeBenefit[]> {
    return this.get<EmployeeBenefit[]>(`/employees/${employeeId}/benefits`);
  }

  /** @param id null for a new one */
  save(
    id: number | null,
    benefit: SaveEmployeeBenefit
  ): Observable<EmployeeBenefit> {
    return id === null
      ? this.post<EmployeeBenefit>(this.endpoint, benefit)
      : this.put<EmployeeBenefit>(`${this.endpoint}/${id}`, benefit);
  }

  previewBatch(query: {
    benefitTypeId: number;
    startDate: string;
    endDate?: string;
    departmentId?: number;
  }): Observable<BenefitBatchPreview> {
    return this.get<BenefitBatchPreview>(`${this.endpoint}/batch`, query);
  }

  saveBatch(batch: SaveBenefitBatch): Observable<{ count: number }> {
    return this.post<{ count: number }>(`${this.endpoint}/batch`, batch);
  }

  remove(id: number): Observable<unknown> {
    return this.delete<unknown>(`${this.endpoint}/${id}`);
  }
}
