import { Injectable } from '@angular/core';
import { Observable } from 'rxjs';
import { BaseHttpService } from './base-http.service';
import { PagedResult } from 'app/contracts/contracts/contract.model';
import {
  Project,
  ProjectDetail,
  SaveProject,
  SaveProjectAssignment,
} from 'app/contracts/projects/project.model';

@Injectable({
  providedIn: 'root',
})
export class ProjectService extends BaseHttpService {
  private readonly endpoint = '/projects';
  private readonly assignments = '/project-assignments';

  search(query: {
    searchTerm?: string;
    pageNumber: number;
    pageSize: number;
  }): Observable<PagedResult<Project>> {
    return this.get<PagedResult<Project>>(this.endpoint, query);
  }

  getProject(id: string | number): Observable<ProjectDetail> {
    return this.get<ProjectDetail>(`${this.endpoint}/${id}`);
  }

  /** @param id null for a new one */
  save(id: number | null, project: SaveProject): Observable<{ id: number }> {
    return id === null
      ? this.post<{ id: number }>(this.endpoint, project)
      : this.put<{ id: number }>(`${this.endpoint}/${id}`, project);
  }

  remove(id: number): Observable<unknown> {
    return this.delete<unknown>(`${this.endpoint}/${id}`);
  }

  /** @param id null for a new one */
  saveAssignment(
    id: number | null,
    assignment: SaveProjectAssignment
  ): Observable<{ id: number }> {
    return id === null
      ? this.post<{ id: number }>(this.assignments, assignment)
      : this.put<{ id: number }>(`${this.assignments}/${id}`, assignment);
  }

  removeAssignment(id: number): Observable<unknown> {
    return this.delete<unknown>(`${this.assignments}/${id}`);
  }
}
