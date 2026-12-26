// Path: GeneralWebApi/Frontend/general-frontend/src/app/features/employees/employee-hierarchy/employee-hierarchy.component.ts
import {
  Component,
  DestroyRef,
  ElementRef,
  Injector,
  afterNextRender,
  computed,
  effect,
  inject,
  signal,
} from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { Router, RouterModule } from '@angular/router';
import { Subject, of, timer } from 'rxjs';
import { catchError, debounce, switchMap, tap } from 'rxjs/operators';
import {
  BaseAvatarComponent,
  BaseButtonComponent,
  BaseErrorComponent,
  BaseLoadingComponent,
  BaseSelectComponent,
  SelectOption,
} from '../../../Shared/components/base';
import { FormOptionsService } from '../../../Shared/services/form-options.service';
import { DetailState } from '../../../Shared/utils/detail-state';
import { createRouteId } from '../../../Shared/utils/route-id';
import { createTranslator } from '../../../Shared/utils/translator';
import { AuthService } from '@core/services/auth.service';
import { BreadcrumbService } from '@core/services/breadcrumb.service';
import { EmployeeService } from '@core/services/employee.service';
import { TranslatePipe } from '@core/pipes/translate.pipe';
import { EmployeeHierarchy } from 'app/contracts/employees/employee.model';
import { TeamRow, buildChart } from './chart-layout';

/** People added by each click on "show more": a manager can have hundreds */
const STEP = 10;

/**
 * Organization chart around one employee: two levels of managers, the
 * colleagues of the same manager and the direct reports
 */
@Component({
  selector: 'app-employee-hierarchy',
  standalone: true,
  imports: [
    RouterModule,
    BaseAvatarComponent,
    BaseButtonComponent,
    BaseErrorComponent,
    BaseLoadingComponent,
    BaseSelectComponent,
    TranslatePipe,
  ],
  templateUrl: './employee-hierarchy.component.html',
  styleUrl: './employee-hierarchy.component.scss',
})
export class EmployeeHierarchyComponent {
  private router = inject(Router);
  private employeeService = inject(EmployeeService);
  private formOptions = inject(FormOptionsService);
  private breadcrumbService = inject(BreadcrumbService);
  private element = inject<ElementRef<HTMLElement>>(ElementRef);
  private injector = inject(Injector);
  private t = createTranslator();

  // Same rule as the API
  readonly canEdit = inject(AuthService)
    .getRolesFromToken()
    .some(role => role === 'Admin' || role === 'Manager');

  readonly state = new DetailState<EmployeeHierarchy>({
    id: createRouteId().id,
    find: id => this.employeeService.getEmployeeHierarchy(id),
  });

  private extra = signal<Record<TeamRow, number>>({ team: 0, reports: 0 });

  chart = computed(() => {
    const person = this.state.item();
    return person && buildChart(person, this.extra());
  });

  summary = computed(() => {
    const person = this.state.item();
    if (!person) return '';
    const { manager, directReportCount: count } = person;
    const key = manager
      ? count
        ? 'managerAndTeam'
        : 'managerOnly'
      : count
        ? 'teamOnly'
        : 'nobody';
    return this.t(`employees.hierarchy.summary.${key}`, {
      name: person.fullName,
      manager: manager?.fullName ?? '',
      people: this.t(
        `employees.hierarchy.${count === 1 ? 'onePerson' : 'people'}`,
        { count }
      ),
    });
  });

  personOptions = signal<SelectOption[]>([]);
  searching = signal(false);
  personSearch$ = new Subject<string>();

  constructor() {
    inject(DestroyRef).onDestroy(() => this.breadcrumbService.pageName.set(''));

    this.personSearch$
      .pipe(
        tap(() => this.searching.set(true)),
        debounce(term => timer(term ? 300 : 0)),
        switchMap(term =>
          this.formOptions
            .employees()(term.trim())
            .pipe(catchError(() => of([] as SelectOption[])))
        ),
        takeUntilDestroyed()
      )
      .subscribe(options => {
        this.personOptions.set(options);
        this.searching.set(false);
      });

    effect(() => {
      const person = this.state.item();
      this.breadcrumbService.pageName.set(person?.fullName ?? '');
      this.extra.set({ team: 0, reports: 0 });
      if (person) this.scrollToPerson();
    });
  }

  showMore(row: TeamRow): void {
    this.extra.update(extra => ({ ...extra, [row]: extra[row] + STEP }));
  }

  moreLabel(hidden: number): string {
    return hidden > STEP
      ? this.t('employees.hierarchy.showMoreOf', { count: STEP, total: hidden })
      : this.t('employees.hierarchy.showMore', { count: hidden });
  }

  openChart(id: number | null | undefined): void {
    if (id) this.router.navigate(['/private/employees', id, 'hierarchy']);
  }

  onPersonSelected(option: SelectOption | SelectOption[]): void {
    if (!Array.isArray(option)) this.openChart(Number(option.value));
  }

  openProfile(): void {
    this.router.navigate(['/private/employees', this.state.item()!.id]);
  }

  getInitials({ firstName, lastName }: EmployeeHierarchy): string {
    return `${firstName?.charAt(0) ?? ''}${lastName?.charAt(0) ?? ''}`.toUpperCase();
  }

  /** On a narrow screen the employee can be outside of the visible part */
  private scrollToPerson(): void {
    afterNextRender(
      () => {
        const scroll =
          this.element.nativeElement.querySelector<HTMLElement>(
            '.chart-scroll'
          );
        const card = scroll?.querySelector<HTMLElement>('[aria-current]');
        if (scroll && card) {
          const area = scroll.getBoundingClientRect();
          const place = card.getBoundingClientRect();
          scroll.scrollLeft +=
            place.left + place.width / 2 - (area.left + area.width / 2);
        }
      },
      { injector: this.injector }
    );
  }
}
