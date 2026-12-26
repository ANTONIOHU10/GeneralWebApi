// Path: GeneralWebApi/Frontend/general-frontend/src/app/features/departments/department-detail/department-detail.component.ts
import {
  Component,
  OnDestroy,
  OnInit,
  computed,
  effect,
  inject,
  input,
  output,
  signal,
  untracked,
} from '@angular/core';
import { FormsModule } from '@angular/forms';
import { RouterModule } from '@angular/router';
import { Subject, Subscription, forkJoin, of } from 'rxjs';
import {
  catchError,
  distinctUntilChanged,
  filter,
  map,
  pairwise,
  takeUntil,
  withLatestFrom,
} from 'rxjs/operators';
import {
  BaseAvatarComponent,
  BaseButtonComponent,
  BaseDrawerComponent,
  BaseDropdownComponent,
  BaseErrorComponent,
  BaseInputComponent,
  BaseLoadingComponent,
  BaseSelectComponent,
  BaseTextareaComponent,
  DropdownItem,
  SelectOption,
} from '../../../Shared/components/base';
import { OperationNotificationService } from '../../../Shared/services';
import { loadFilterOptions } from '../../../Shared/utils/filter-options';
import { getInitials } from '../../../Shared/utils/initials';
import { AuthService } from '@core/services/auth.service';
import { DepartmentService } from '@core/services/department.service';
import { EmployeeService } from '@core/services/employee.service';
import { LocaleService } from '@core/services/locale.service';
import { TranslationService } from '@core/services/translation.service';
import { TranslatePipe } from '@core/pipes/translate.pipe';
import { asUtc } from '@core/utils/date.util';
import { DepartmentFacade } from '@store/department/department.facade';
import { Department } from 'app/contracts/departments/department.model';
import { Employee } from 'app/contracts/employees/employee.model';

interface DepartmentForm {
  name: string;
  code: string;
  parentDepartmentId: number | null;
  description: string;
}

const EMPTY_FORM: DepartmentForm = {
  name: '',
  code: '',
  parentDepartmentId: null,
  description: '',
};

/**
 * Panel of one department beside the list: its details, or the form to edit it
 */
@Component({
  selector: 'app-department-detail',
  standalone: true,
  imports: [
    FormsModule,
    RouterModule,
    BaseAvatarComponent,
    BaseButtonComponent,
    BaseDrawerComponent,
    BaseDropdownComponent,
    BaseErrorComponent,
    BaseInputComponent,
    BaseLoadingComponent,
    BaseSelectComponent,
    BaseTextareaComponent,
    TranslatePipe,
  ],
  templateUrl: './department-detail.component.html',
  styleUrls: ['./department-detail.component.scss'],
})
export class DepartmentDetailComponent implements OnInit, OnDestroy {
  private departmentFacade = inject(DepartmentFacade);
  private departmentService = inject(DepartmentService);
  private employeeService = inject(EmployeeService);
  private operationNotification = inject(OperationNotificationService);
  private localeService = inject(LocaleService);
  private translationService = inject(TranslationService);
  private destroy$ = new Subject<void>();
  private loadRequest?: Subscription;
  private language = signal(''); // Texts and dates follow the language

  /** The panel is open while this is set */
  departmentId = input<string | null>(null);
  /** Open the form right away */
  startWithEdit = input(false);

  closeEvent = output<void>();
  deleteDepartment = output<Department>();

  readonly getInitials = getInitials;
  // Same rules as the API
  private roles = inject(AuthService).getRolesFromToken();
  readonly canDelete = this.roles.includes('Admin');
  readonly canEdit = this.canDelete || this.roles.includes('Manager');

  department = signal<Department | null>(null);
  error = signal<string | null>(null);
  employees = signal<{ total: number; first: Employee[] } | null>(null);
  children = signal<Department[]>([]);

  editing = signal(false);
  saving = signal(false);
  form = signal<DepartmentForm>(EMPTY_FORM);
  changed = signal(false);
  errors = signal<{ name?: string; code?: string }>({});

  parentSearch$ = new Subject<string>();
  parentOptions = signal<SelectOption[]>([]);
  private levels = new Map<number, number>(); // Of the departments in the options

  menuItems = computed<DropdownItem[]>(() => {
    this.language();
    return [
      {
        label: this.translationService.translate('common.delete'),
        icon: 'delete',
        danger: true,
        onClick: () => this.deleteDepartment.emit(this.department()!),
      },
    ];
  });

  /** Where the department is: Technology / R&D */
  place = computed(() => {
    const department = this.department();
    return department?.parentDepartmentName
      ? `${department.parentDepartmentName} / ${department.name}`
      : '';
  });

  createdOn = computed(() => {
    this.language();
    const createdAt = this.department()?.createdAt;
    return createdAt ? this.localeService.formatLongDay(asUtc(createdAt)) : '—';
  });

  levelHint = computed(() => {
    this.language();
    const parentId = this.form().parentDepartmentId;
    return parentId === null
      ? this.translationService.translate('departments.detail.levelTop')
      : this.translationService.translate('departments.detail.levelHint', {
          level: (this.levels.get(parentId) ?? 0) + 1,
        });
  });

  constructor() {
    effect(() => {
      this.departmentId();
      untracked(() => this.open());
    });
  }

  ngOnInit(): void {
    // Wait for translations to load before initializing the texts
    this.translationService
      .getTranslationsLoaded$()
      .pipe(
        distinctUntilChanged(),
        filter(loaded => loaded),
        takeUntil(this.destroy$)
      )
      .subscribe(() =>
        this.language.set(this.localeService.getCurrentLanguage())
      );

    this.setupParentOptions();
    this.listenToSaved();
  }

  ngOnDestroy(): void {
    this.destroy$.next();
    this.destroy$.complete();
  }

  private open(): void {
    this.department.set(null);
    this.employees.set(null);
    this.children.set([]);
    this.leaveForm();
    this.editing.set(this.startWithEdit() && this.canEdit);
    this.load();
  }

  load(): void {
    this.loadRequest?.unsubscribe();
    this.error.set(null);
    const id = this.departmentId();
    if (id === null) return;

    this.loadRequest = new Subscription();
    this.loadRequest.add(
      this.departmentService.getDepartmentById(id).subscribe({
        next: department => {
          this.department.set(department);
          if (this.editing()) this.fillForm(department);
        },
        error: error =>
          this.error.set(error.message || 'Failed to load department'),
      })
    );
    // Without these the details are still useful
    this.loadRequest.add(
      forkJoin({
        employees: this.employeeService.getEmployees({
          departmentId: Number(id),
          pageNumber: 1,
          pageSize: 3,
        }),
        children: this.departmentService.getDepartmentsByParent(Number(id)),
      })
        .pipe(catchError(() => of(null)))
        .subscribe(found => {
          if (!found) return;
          const { data, pagination } =
            found.employees as typeof found.employees & {
              pagination?: { totalItems: number };
            };
          const first = data ?? [];
          this.employees.set({
            total: pagination?.totalItems ?? first.length,
            first,
          });
          this.children.set(found.children);
        })
    );
  }

  edit(): void {
    this.fillForm(this.department()!);
    this.editing.set(true);
  }

  cancel(): void {
    this.leaveForm();
  }

  change(values: Partial<DepartmentForm>): void {
    this.form.update(form => ({ ...form, ...values }));
    this.changed.set(true);
    this.errors.set({});
  }

  save(): void {
    const department = this.department();
    if (!department || this.saving()) return;

    const form = this.form();
    const name = form.name.trim();
    const code = form.code.trim();
    const errors = {
      name: this.checkName(name),
      code: this.checkCode(code),
    };
    this.errors.set(errors);
    if (errors.name || errors.code) {
      document
        .getElementById(errors.name ? 'department-name' : 'department-code')
        ?.focus();
      return;
    }

    this.saving.set(true);
    this.operationNotification.trackOperation({
      type: 'update',
      employeeName: name,
    });
    this.departmentFacade.updateDepartment(department.id, {
      name,
      code,
      description: form.description.trim(),
      parentDepartmentId: form.parentDepartmentId,
    });
  }

  getFullName(employee: Employee): string {
    return `${employee.firstName} ${employee.lastName}`;
  }

  getChildFacts(child: Department): string {
    this.language();
    return `${child.code} · ${this.translationService.translate(
      child.employeeCount === 1
        ? 'departments.detail.oneEmployee'
        : 'departments.detail.employeeCount',
      { count: child.employeeCount ?? 0 }
    )}`;
  }

  private checkName(name: string): string | undefined {
    if (!name) return 'departments.detail.errors.nameRequired';
    return name.length > 100
      ? 'departments.detail.errors.nameTooLong'
      : undefined;
  }

  private checkCode(code: string): string | undefined {
    if (!code) return 'departments.detail.errors.codeRequired';
    if (code.length > 20) return 'departments.detail.errors.codeTooLong';
    return /^[A-Z0-9_-]+$/.test(code)
      ? undefined
      : 'departments.detail.errors.codeInvalid';
  }

  private fillForm(department: Department): void {
    const parentId = department.parentDepartmentId ?? null;
    const noParent = { value: null, label: this.noParentLabel() };
    if (parentId === null) {
      this.parentOptions.set([noParent]);
    } else {
      this.levels.set(parentId, department.level - 1);
      this.parentOptions.set([
        noParent,
        { value: parentId, label: department.parentDepartmentName ?? '' },
      ]);
    }
    this.form.set({
      name: department.name,
      code: department.code,
      parentDepartmentId: parentId,
      description: department.description,
    });
    this.changed.set(false);
    this.errors.set({});
  }

  private leaveForm(): void {
    this.editing.set(false);
    this.saving.set(false);
    this.changed.set(false);
    this.errors.set({});
  }

  private noParentLabel(): string {
    return this.translationService.translate('departments.detail.noParent');
  }

  private setupParentOptions(): void {
    loadFilterOptions({
      search$: this.parentSearch$,
      find: searchTerm =>
        this.departmentService
          .getDepartments({ searchTerm, pageNumber: 1, pageSize: 100 })
          .pipe(
            map(({ data }) => {
              const found = (data ?? []).filter(d => !this.isInside(d));
              found.forEach(d => this.levels.set(Number(d.id), d.level));
              return found.map(d => ({
                value: Number(d.id),
                label: `${d.name} (${d.code})`,
              }));
            })
          ),
      allLabel: () => this.noParentLabel(),
      options: this.parentOptions,
      selectedId: () => this.form().parentDepartmentId,
      destroy$: this.destroy$,
    });
  }

  /** The department itself and those below it can not be its parent */
  private isInside(other: Department): boolean {
    const department = this.department();
    return (
      !!department &&
      (other.id === department.id ||
        (!!department.path && other.path.startsWith(`${department.path}/`)))
    );
  }

  private listenToSaved(): void {
    this.departmentFacade.operationInProgress$
      .pipe(
        pairwise(),
        filter(
          ([before, now]) =>
            before.loading && before.operation === 'update' && !now.loading
        ),
        withLatestFrom(this.departmentFacade.error$),
        takeUntil(this.destroy$)
      )
      .subscribe(([, error]) => {
        this.saving.set(false);
        if (error) {
          // Already shown as a notification. The list behind is still right.
          this.departmentFacade.clearError();
          return;
        }
        this.leaveForm();
        this.load();
        // The departments below may have moved too
        this.departmentFacade.loadDepartments();
      });
  }
}
