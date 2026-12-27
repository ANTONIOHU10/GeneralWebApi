// Path: GeneralWebApi/Frontend/general-frontend/src/app/Shared/services/form-options.service.ts
import { Injectable, inject } from '@angular/core';
import { Observable } from 'rxjs';
import { map, tap } from 'rxjs/operators';
import { DepartmentService } from '@core/services/department.service';
import { EmployeeService } from '@core/services/employee.service';
import { PositionService } from '@core/services/position.service';
import { UserService } from '@core/services/user.service';
import { Employee } from 'app/contracts/employees/employee.model';
import { SelectOption } from '../components/base/base-select/base-select.component';

const PAGE = { pageNumber: 1, pageSize: 100 };

/**
 * Options of the selects in forms, searched on the server because the lists
 * are too long to load at once. Use the functions as `loadOptions` of a field.
 */
@Injectable({ providedIn: 'root' })
export class FormOptionsService {
  private departmentService = inject(DepartmentService);
  private employeeService = inject(EmployeeService);
  private positionService = inject(PositionService);
  private userService = inject(UserService);

  private approverNames = new Map<string, string>();

  /** @param none label of the option to choose no department */
  departments =
    (none?: string) =>
    (searchTerm: string): Observable<SelectOption[]> =>
      this.departmentService.getDepartments({ searchTerm, ...PAGE }).pipe(
        map(({ data }) => [
          ...noneOption(none),
          ...(data ?? []).map(({ id, name, code }) => ({
            value: Number(id),
            label: `${name} (${code})`,
          })),
        ])
      );

  positions =
    (none?: string, exceptId?: string) =>
    (searchTerm: string): Observable<SelectOption[]> =>
      this.positionService.getPositions({ searchTerm, ...PAGE }).pipe(
        map(({ data }) => [
          ...noneOption(none),
          ...(data ?? [])
            .filter(({ id }) => id !== exceptId)
            .map(({ id, title, code }) => ({
              value: Number(id),
              label: `${title} (${code})`,
            })),
        ])
      );

  employees =
    (none?: string) =>
    (searchTerm: string): Observable<SelectOption[]> =>
      this.employeeService
        .getEmployees({ searchTerm, ...PAGE })
        .pipe(
          map(({ data }) => [
            ...noneOption(none),
            ...(data ?? []).map(toEmployeeOption),
          ])
        );

  managers =
    (none?: string, exceptId?: string) =>
    (searchTerm: string): Observable<SelectOption[]> =>
      this.employeeService.getManagers(searchTerm, exceptId).pipe(
        map(found => [
          ...noneOption(none),
          ...found.map(({ id, firstName, lastName, employeeNumber }) => ({
            value: id,
            label: `${firstName} ${lastName}`,
            description: employeeNumber ?? undefined,
          })),
        ])
      );

  /** Users who can approve something. The values are their ids as text. */
  approvers =
    () =>
    (searchTerm: string): Observable<SelectOption[]> =>
      this.userService.getUsersWithEmployee().pipe(
        tap(users =>
          users.forEach(user =>
            this.approverNames.set(
              String(user.userId),
              user.employeeName || user.username
            )
          )
        ),
        map(users => {
          const term = searchTerm.toLowerCase();
          return users
            .filter(user =>
              `${user.employeeName ?? ''} ${user.username} ${user.email}`
                .toLowerCase()
                .includes(term)
            )
            .map(user => ({
              value: String(user.userId),
              label: user.employeeName || user.username,
              description: [user.role, user.positionName, user.departmentName]
                .filter(Boolean)
                .join(' · '),
            }));
        })
      );

  /** Name of an approver that was among the options */
  getApproverName(userId: string): string {
    return this.approverNames.get(userId) ?? `#${userId}`;
  }
}

export function toEmployeeOption(employee: Employee): SelectOption {
  return {
    value: Number(employee.id),
    label: `${employee.firstName} ${employee.lastName}`,
    description: [
      employee.position,
      employee.department,
      employee.employeeNumber,
    ]
      .filter(Boolean)
      .join(' · '),
  };
}

function noneOption(label?: string): SelectOption[] {
  return label ? [{ value: null, label }] : [];
}
