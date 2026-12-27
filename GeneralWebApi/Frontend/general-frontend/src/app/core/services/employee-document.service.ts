// Path: GeneralWebApi/Frontend/general-frontend/src/app/core/services/employee-document.service.ts
import { Injectable } from '@angular/core';
import { Observable } from 'rxjs';
import { BaseHttpService } from './base-http.service';
import { PagedResult } from './audit-log.service';
import { EmployeeDocument } from 'app/contracts/employee-documents/employee-document.model';

/**
 * Educations, certifications and identity documents: their endpoints work alike
 */
@Injectable({
  providedIn: 'root',
})
export class EmployeeDocumentService extends BaseHttpService {
  search(
    endpoint: string,
    params: Record<string, unknown>
  ): Observable<PagedResult<EmployeeDocument>> {
    return this.get<PagedResult<EmployeeDocument>>(endpoint, params);
  }

  getById(endpoint: string, id: string): Observable<EmployeeDocument> {
    return this.get<EmployeeDocument>(`${endpoint}/${id}`);
  }

  create(
    endpoint: string,
    values: Record<string, unknown>
  ): Observable<EmployeeDocument> {
    return this.post<EmployeeDocument>(endpoint, values);
  }

  update(
    endpoint: string,
    id: number,
    values: Record<string, unknown>
  ): Observable<EmployeeDocument> {
    return this.put<EmployeeDocument>(`${endpoint}/${id}`, { ...values, id });
  }

  remove(endpoint: string, id: number): Observable<EmployeeDocument> {
    return this.delete<EmployeeDocument>(`${endpoint}/${id}`);
  }
}
