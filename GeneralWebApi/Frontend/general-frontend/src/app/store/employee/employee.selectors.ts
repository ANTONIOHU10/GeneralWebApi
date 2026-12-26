// Path: GeneralWebApi/Frontend/general-frontend/src/app/store/employee/employee.selectors.ts
import { createFeatureSelector, createSelector } from '@ngrx/store';
import { EmployeeState } from './employee.state';

// 选择整个 employee 状态
export const selectEmployeeState =
  createFeatureSelector<EmployeeState>('employee');

// 基础选择器
export const selectAllEmployees = createSelector(
  selectEmployeeState,
  (state: EmployeeState) => state.employees
);

export const selectSelectedEmployee = createSelector(
  selectEmployeeState,
  (state: EmployeeState) => state.selectedEmployee
);

export const selectEmployeeLoading = createSelector(
  selectEmployeeState,
  (state: EmployeeState) => state.loading
);

export const selectEmployeeError = createSelector(
  selectEmployeeState,
  (state: EmployeeState) => state.error
);

export const selectEmployeePagination = createSelector(
  selectEmployeeState,
  (state: EmployeeState) => state.pagination
);

export const selectEmployeeFilters = createSelector(
  selectEmployeeState,
  (state: EmployeeState) => state.filters
);

export const selectOperationInProgress = createSelector(
  selectEmployeeState,
  (state: EmployeeState) => state.operationInProgress
);

// 复合选择器
export const selectEmployeeById = (id: string) =>
  createSelector(selectAllEmployees, employees =>
    employees.find(employee => employee.id === id)
  );

export const selectEmployeesByDepartment = (department: string) =>
  createSelector(selectAllEmployees, employees =>
    employees.filter(employee => employee.department === department)
  );

export const selectActiveEmployees = createSelector(
  selectAllEmployees,
  employees => employees.filter(employee => employee.status === 'Active')
);

export const selectEmployeeStats = createSelector(
  selectAllEmployees,
  employees => {
    const total = employees.length;
    const active = employees.filter(emp => emp.status === 'Active').length;
    const inactive = employees.filter(emp => emp.status === 'Inactive').length;
    const terminated = employees.filter(
      emp => emp.status === 'Terminated'
    ).length;

    const departments = [
      ...new Set(employees.map(emp => emp.department).filter(Boolean)),
    ];

    return {
      total,
      active,
      inactive,
      terminated,
      departments: departments.length,
    };
  }
);

export const selectIsEmployeeLoading = (
  operation?: 'create' | 'update' | 'delete'
) =>
  createSelector(selectOperationInProgress, operationState => {
    if (!operation) return operationState.loading;
    return operationState.loading && operationState.operation === operation;
  });

export const selectIsEmployeeOperationInProgress = createSelector(
  selectOperationInProgress,
  operationState => operationState.loading
);
