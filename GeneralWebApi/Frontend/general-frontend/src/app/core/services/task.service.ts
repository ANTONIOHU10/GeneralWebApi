// Path: GeneralWebApi/Frontend/general-frontend/src/app/core/services/task.service.ts
import { Injectable } from '@angular/core';
import { EMPTY, Observable, expand, map, reduce, switchMap } from 'rxjs';
import { BaseHttpService } from './base-http.service';
import {
  Task,
  BackendTask,
  CreateTaskRequest,
  UpdateTaskRequest,
  TaskSearchParams,
  TaskListDto,
} from 'app/contracts/tasks/task.model';
import { ApiResponse } from 'app/contracts/common/api-response';
import { PagedResult } from 'app/contracts/contracts/contract.model';

@Injectable({
  providedIn: 'root',
})
export class TaskService extends BaseHttpService {
  private readonly endpoint = '/tasks';

  // Transform backend data format to frontend format
  private transformBackendTask(backendTask: BackendTask): Task {
    return {
      id: backendTask.id.toString(),
      title: backendTask.title,
      description: backendTask.description || null,
      status: backendTask.status as Task['status'],
      priority: backendTask.priority as Task['priority'],
      dueDate: backendTask.dueDate || null,
      completedAt: backendTask.completedAt || null,
      userId: backendTask.userId,
      category: backendTask.category || null,
      estimatedHours: backendTask.estimatedHours || null,
      actualHours: backendTask.actualHours || null,
      createdAt: backendTask.createdAt,
      createdBy: backendTask.createdBy,
      updatedAt: backendTask.updatedAt || null,
      updatedBy: backendTask.updatedBy || null,
    };
  }

  // Get paginated list of tasks
  getTasks(params?: TaskSearchParams): Observable<ApiResponse<Task[]>> {
    return this.get<ApiResponse<PagedResult<TaskListDto>>>(
      this.endpoint,
      params as Record<string, unknown>,
      { extractData: false } // Don't extract data, need to handle pagination
    ).pipe(
      map((response: ApiResponse<PagedResult<TaskListDto>>) => {
        if (!response.data) {
          throw new Error(response.message || 'Response data is missing');
        }
        // Transform TaskListDto to Task format
        const tasks: Task[] = response.data.items.map((item: TaskListDto) => ({
          id: item.id.toString(),
          title: item.title,
          description: item.description || null,
          status: item.status as Task['status'],
          priority: item.priority as Task['priority'],
          dueDate: item.dueDate || null,
          completedAt: null, // Not in TaskListDto
          userId: '', // Not in TaskListDto
          category: item.category || null,
          estimatedHours: null, // Not in TaskListDto
          actualHours: null, // Not in TaskListDto
          createdAt: item.createdAt,
          createdBy: '', // Not in TaskListDto
          updatedAt: null, // Not in TaskListDto
          updatedBy: null, // Not in TaskListDto
          isOverdue: item.isOverdue,
        }));
        return {
          ...response,
          data: tasks,
          pagination: {
            totalItems: response.data.totalCount,
            currentPage: response.data.pageNumber,
            pageSize: response.data.pageSize,
            totalPages: Math.ceil(
              response.data.totalCount / response.data.pageSize
            ),
          },
        };
      })
    );
  }

  // Get all tasks of the user. The backend allows 100 per page.
  getAllTasks(): Observable<Task[]> {
    const getPage = (pageNumber: number) =>
      this.getTasks({ pageNumber, pageSize: 100 }).pipe(
        map(({ data = [] }) => ({ pageNumber, tasks: data }))
      );
    return getPage(1).pipe(
      expand(({ pageNumber, tasks }) =>
        tasks.length === 100 ? getPage(pageNumber + 1) : EMPTY
      ),
      reduce((all, { tasks }) => [...all, ...tasks], [] as Task[])
    );
  }

  // Get task by ID
  getTaskById(id: string): Observable<Task> {
    return this.get<BackendTask>(`${this.endpoint}/${id}`).pipe(
      map(backendTask => this.transformBackendTask(backendTask))
    );
  }

  // Create new task
  createTask(task: CreateTaskRequest): Observable<Task> {
    return this.post<BackendTask>(this.endpoint, task).pipe(
      map(backendTask => this.transformBackendTask(backendTask))
    );
  }

  /** Creates what the assistant has prepared, exactly as it was shown */
  confirmProposal(id: string): Observable<BackendTask> {
    return this.post<BackendTask>(`${this.endpoint}/assistant/${id}`, {});
  }

  // Update task
  updateTask(
    id: string,
    task: Omit<UpdateTaskRequest, 'id'>
  ): Observable<Task> {
    const updateRequest: UpdateTaskRequest = {
      id: parseInt(id, 10),
      ...task,
    };
    return this.put<BackendTask>(`${this.endpoint}/${id}`, updateRequest).pipe(
      map(backendTask => this.transformBackendTask(backendTask))
    );
  }

  // Change some fields of a task. The backend replaces the whole task, so the
  // other fields are sent back as they are.
  changeTask(id: string, changes: Partial<Task>): Observable<Task> {
    return this.getTaskById(id).pipe(
      switchMap(task => {
        const changed = { ...task, ...changes };
        return this.updateTask(id, {
          title: changed.title,
          description: changed.description,
          status: changed.status,
          priority: changed.priority,
          dueDate: changed.dueDate,
          completedAt: null, // Set and cleared by the backend with the status
          category: changed.category,
          estimatedHours: changed.estimatedHours,
          actualHours: changed.actualHours,
        });
      })
    );
  }

  // Delete task
  deleteTask(id: string): Observable<void> {
    return this.delete<void>(`${this.endpoint}/${id}`);
  }
}
