// Path: GeneralWebApi/Frontend/general-frontend/src/app/Shared/components/user-profile-modal/user-profile-modal.component.ts
import {
  Component,
  computed,
  inject,
  input,
  output,
  signal,
} from '@angular/core';
import { Router } from '@angular/router';
import { of } from 'rxjs';
import { catchError, filter, switchMap, take } from 'rxjs/operators';
import {
  BaseButtonComponent,
  BaseDetailComponent,
  DetailSection,
} from '../base';
import { DialogService } from '../../services/dialog.service';
import { NotificationService } from '../../services/notification.service';
import { createTranslator } from '../../utils/translator';
import { RuntimeConfigService } from '@core/config/runtime-config.service';
import { AuthService } from '@core/services/auth.service';
import { LocaleService } from '@core/services/locale.service';
import { TokenService } from '@core/services/token.service';
import { TranslatePipe } from '@core/pipes/translate.pipe';
import { Employee } from 'app/contracts/employees/employee.model';
import { User } from 'app/users/user.model';
import {
  getEmploymentTypeLabelKey,
  getStatusLabelKey,
  getStatusVariant,
} from '../../../features/employees/employee-status';
import { createPersonalDataExport } from '../../../features/employees/personal-data-export';
import { getRoleLabel } from '../../../features/users/user-form';

/**
 * Panel with the account of the current user and the employee it belongs to
 */
@Component({
  selector: 'app-user-profile-modal',
  standalone: true,
  imports: [BaseButtonComponent, BaseDetailComponent, TranslatePipe],
  template: `
    <app-base-detail
      [isOpen]="isOpen()"
      [title]="name()"
      [subtitle]="'profile.title' | translate"
      [sections]="sections()"
      (closeEvent)="closeEvent.emit()"
    >
      <div class="actions">
        @if (employee(); as employee) {
          <app-base-button
            [text]="'selfService.change' | translate"
            icon="edit"
            variant="outline"
            (buttonClick)="openPage('/private/my-details')"
          ></app-base-button>
          <app-base-button
            [text]="'employees.personalData.exportOwn' | translate"
            icon="download"
            variant="outline"
            [loading]="personalData.exporting()"
            [disabled]="personalData.exporting()"
            (buttonClick)="personalData.start(employee.id, name())"
          ></app-base-button>
        }
        <app-base-button
          [text]="'security.title' | translate"
          icon="security"
          variant="outline"
          (buttonClick)="openPage('/private/security')"
        ></app-base-button>
        <app-base-button
          [text]="'auth.logout' | translate"
          icon="logout"
          variant="outline"
          [loading]="loggingOut()"
          [disabled]="loggingOut()"
          (buttonClick)="logout()"
        ></app-base-button>
      </div>
    </app-base-detail>
  `,
  styles: `
    .actions {
      display: flex;
      flex-wrap: wrap;
      gap: var(--spacing-3);
    }
  `,
})
export class UserProfileModalComponent {
  private authService = inject(AuthService);
  private tokenService = inject(TokenService);
  private router = inject(Router);
  private notificationService = inject(NotificationService);
  private dialogService = inject(DialogService);
  private localeService = inject(LocaleService);
  private appName = inject(RuntimeConfigService).config.appName;
  private t = createTranslator();
  readonly personalData = createPersonalDataExport();

  employee = input<Employee | null>(null);
  user = input<User | null>(null);
  isOpen = input(false);
  closeEvent = output<void>();

  loggingOut = signal(false);

  name = computed(() => {
    const person = this.employee() ?? this.user();
    return (
      `${person?.firstName ?? ''} ${person?.lastName ?? ''}`.trim() ||
      this.user()?.userName ||
      ''
    );
  });

  sections = computed<DetailSection[]>(() => {
    const user = this.user();
    const employee = this.employee();
    const field = (key: string, value: string | null | undefined) => ({
      label: this.t(`profile.fields.${key}`),
      value,
    });
    const sections: DetailSection[] = [];

    if (user) {
      sections.push({
        title: this.t('profile.sections.userInformation'),
        fields: [
          field('username', user.userName),
          field('email', user.email),
          field(
            'role',
            user.roles.map(role => getRoleLabel(this.t, role)).join(', ')
          ),
        ],
      });
    }

    if (employee) {
      const { address, emergencyContact: contact } = employee;
      sections.push(
        {
          title: this.t('employees.detail.sections.work'),
          fields: [
            field('employeeNumber', employee.employeeNumber),
            {
              ...field('status', this.t(getStatusLabelKey(employee.status))),
              type: 'badge' as const,
              badgeVariant: getStatusVariant(employee.status),
            },
            field('position', employee.position),
            field('department', employee.department),
            field('manager', employee.managerName),
            field(
              'hireDate',
              employee.hireDate &&
                this.localeService.formatDay(employee.hireDate, 'long')
            ),
            field(
              'employmentType',
              employee.employmentType &&
                this.t(getEmploymentTypeLabelKey(employee.employmentType))
            ),
            field(
              'salary',
              employee.salary
                ? `${this.localeService.formatNumber(employee.salary)} ${employee.salaryCurrency ?? ''}`.trim()
                : null
            ),
          ],
        },
        {
          title: this.t('employees.detail.sections.contact'),
          fields: [
            field('workEmail', employee.email),
            field('phone', employee.phone),
            field(
              'address',
              [
                address?.street,
                [address?.zipCode, address?.city].filter(Boolean).join(' '),
                address?.country,
              ]
                .filter(Boolean)
                .join(', ')
            ),
            field('taxCode', employee.taxCode),
          ],
        },
        {
          title: this.t('employees.detail.sections.emergencyContact'),
          fields: [
            field('name', contact?.name),
            field('relation', contact?.relation),
            field('phone', contact?.phone),
          ],
        }
      );
    }
    return sections;
  });

  openPage(path: string): void {
    this.closeEvent.emit();
    this.router.navigate([path]);
  }

  logout(): void {
    this.dialogService
      .confirm({
        title: this.t('profile.logout.confirmTitle', { app: this.appName }),
        message: this.t('profile.logout.confirmMessage'),
        confirmText: this.t('profile.logout.confirm'),
        cancelText: this.t('common.cancel'),
        confirmVariant: 'primary',
      })
      .pipe(
        take(1),
        filter(Boolean),
        switchMap(() => {
          this.loggingOut.set(true);
          const refreshToken = this.tokenService.getRefreshToken();
          return refreshToken
            ? this.authService.logout({ refreshToken }).pipe(
                // Signed out here in any case
                catchError(() => of(null))
              )
            : of(null);
        })
      )
      .subscribe(() => {
        this.loggingOut.set(false);
        this.tokenService.clearAllTokens();
        this.notificationService.success(
          this.t('profile.logout.successTitle'),
          this.t('profile.logout.successMessage')
        );
        this.closeEvent.emit();
        this.router.navigate(['/login']);
      });
  }
}
