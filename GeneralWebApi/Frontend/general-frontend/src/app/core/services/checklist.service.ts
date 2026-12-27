import { Injectable } from '@angular/core';
import { Observable } from 'rxjs';
import { BaseHttpService } from './base-http.service';
import { PagedResult } from './audit-log.service';

export type ChecklistKind = 'Onboarding' | 'Offboarding';
export type ChecklistResponsible = 'HR' | 'Manager';

export interface ChecklistItem {
  id: number;
  /** Item of the template, or null for one with a title of its own */
  key?: string | null;
  title?: string | null;
  responsible: ChecklistResponsible;
  dueDate: string;
  completedAt?: string | null;
  completedBy?: string | null;
  canComplete: boolean;
}

/** What to do when somebody starts or leaves */
export interface Checklist {
  id: number;
  employeeId: number;
  employeeName: string;
  departmentName?: string | null;
  kind: ChecklistKind;
  /** First or last day of work */
  referenceDate: string;
  items: ChecklistItem[];
}

export interface ChecklistSearch {
  completed: boolean;
  employeeId?: number;
  searchTerm?: string;
  pageNumber: number;
  pageSize: number;
}

export type NewChecklistItem = Required<
  Pick<ChecklistItem, 'responsible' | 'dueDate'>
> & { title: string };

@Injectable({
  providedIn: 'root',
})
export class ChecklistService extends BaseHttpService {
  private readonly endpoint = '/checklists';

  /** All for HR, those of the direct reports for others */
  search(search: ChecklistSearch): Observable<PagedResult<Checklist>> {
    return this.get<PagedResult<Checklist>>(this.endpoint, { ...search });
  }

  start(employeeId: number, kind: ChecklistKind): Observable<unknown> {
    return this.post(this.endpoint, { employeeId, kind });
  }

  remove(id: number): Observable<unknown> {
    return this.delete(`${this.endpoint}/${id}`);
  }

  addItem(id: number, item: NewChecklistItem): Observable<unknown> {
    return this.post(`${this.endpoint}/${id}/items`, item);
  }

  setDone(id: number, itemId: number, done: boolean): Observable<unknown> {
    return this.put(`${this.endpoint}/${id}/items/${itemId}`, { done });
  }

  removeItem(id: number, itemId: number): Observable<unknown> {
    return this.delete(`${this.endpoint}/${id}/items/${itemId}`);
  }
}
