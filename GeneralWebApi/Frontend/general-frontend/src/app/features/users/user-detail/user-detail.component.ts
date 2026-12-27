// Path: GeneralWebApi/Frontend/general-frontend/src/app/features/users/user-detail/user-detail.component.ts
import {
  Component,
  computed,
  effect,
  inject,
  input,
  output,
  signal,
} from '@angular/core';
import { filter, take } from 'rxjs/operators';
import {
  BaseDetailComponent,
  DetailSection,
  DropdownItem,
  FormValues,
} from '../../../Shared/components/base';
import { DialogService } from '../../../Shared/services/dialog.service';
import { FormOptionsService } from '../../../Shared/services/form-options.service';
import { DetailState } from '../../../Shared/utils/detail-state';
import { SaveState } from '../../../Shared/utils/save-state';
import { createTranslator } from '../../../Shared/utils/translator';
import { AuthService } from '@core/services/auth.service';
import { LocaleService } from '@core/services/locale.service';
import { UserService, UserWithEmployee } from '@core/services/user.service';
import { TwoFactorService } from '@core/services/two-factor.service';
import { asUtc } from '@core/utils/date.util';
import { getRoleLabel, getUserForm, getUserValues } from '../user-form';

/**
 * Panel of one user beside the list: the details, or the form to edit them
 */
@Component({
  selector: 'app-user-detail',
  standalone: true,
  imports: [BaseDetailComponent],
  template: `
    <app-base-detail
      [isOpen]="userId() !== null"
      [title]="title()"
      [subtitle]="state.item()?.email ?? ''"
      [sections]="sections()"
      [loading]="state.loading()"
      [error]="state.error()"
      [canEdit]="canEdit()"
      [menuItems]="menuItems()"
      [(editing)]="state.editing"
      [editTitle]="editTitle()"
      [formConfig]="formConfig()"
      [formData]="formData()"
      [saving]="saveState.saving()"
      (save)="save($event)"
      (retry)="state.load()"
      (closeEvent)="closeEvent.emit()"
    ></app-base-detail>
  `,
})
export class UserDetailComponent {
  private userService = inject(UserService);
  private authService = inject(AuthService);
  private twoFactorService = inject(TwoFactorService);
  private dialogService = inject(DialogService);
  private localeService = inject(LocaleService);
  private formOptions = inject(FormOptionsService);
  private t = createTranslator();

  /** The panel is open while this is set */
  userId = input<string | null>(null);
  startWithEdit = input(false);

  closeEvent = output<void>();
  userUpdated = output<void>();
  deleteUser = output<UserWithEmployee>();

  private isAdmin = this.authService.getRolesFromToken().includes('Admin');
  private ownId = this.authService.getUserFromToken()?.id;

  readonly saveState = new SaveState();
  readonly state = new DetailState<UserWithEmployee>({
    id: this.userId,
    find: id => this.userService.getUserWithEmployee(Number(id)),
    startWithEdit: this.startWithEdit,
    canEdit: user => this.mayEdit(user),
  });

  title = computed(() => {
    const user = this.state.item();
    return user?.employeeName || user?.username || '';
  });
  canEdit = computed(() => {
    const user = this.state.item();
    return !!user && this.mayEdit(user);
  });
  editTitle = computed(() => this.t('users.detail.title.edit'));
  formData = computed(() => getUserValues(this.state.item()));
  formConfig = computed(() => ({
    ...getUserForm(this.t, this.isAdmin, this.formOptions, this.state.item()),
    showButtons: false,
  }));

  /** Only an admin can read it; null while unknown */
  private twoFactor = signal<boolean | null>(null);

  constructor() {
    effect(onCleanup => {
      const user = this.state.item();
      this.twoFactor.set(null);
      if (!user || !this.isAdmin) return;
      const request = this.twoFactorService.getStatusOf(user.userId).subscribe({
        next: status => this.twoFactor.set(!!status.enabledAt),
        error: () => this.twoFactor.set(null),
      });
      onCleanup(() => request.unsubscribe());
    });
  }

  menuItems = computed<DropdownItem[]>(() =>
    this.isAdmin
      ? [
          // The own one is turned off with a code on the security page
          ...(this.twoFactor() &&
          String(this.state.item()?.userId) !== this.ownId
            ? [
                {
                  label: this.t('security.reset.title'),
                  icon: 'lock_reset',
                  onClick: () => this.resetTwoFactor(),
                },
              ]
            : []),
          {
            label: this.t('common.delete'),
            icon: 'delete',
            danger: true,
            onClick: () => this.deleteUser.emit(this.state.item()!),
          },
        ]
      : []
  );

  sections = computed<DetailSection[]>(() => {
    const user = this.state.item();
    if (!user) return [];
    const field = (key: string) => this.t(`users.form.${key}`);
    return [
      {
        title: field('account'),
        fields: [
          { label: field('username'), value: user.username },
          { label: field('email'), value: user.email },
          { label: field('phone'), value: user.phoneNumber },
          { label: field('role'), value: getRoleLabel(this.t, user.role) },
          ...(this.twoFactor() === null
            ? []
            : [
                {
                  label: this.t('security.twoFactor'),
                  value: this.t(
                    this.twoFactor() ? 'security.on' : 'security.off'
                  ),
                },
              ]),
          {
            label: this.t('common.created'),
            value: this.localeService.formatLongDay(asUtc(user.createdAt)),
          },
        ],
      },
      {
        title: field('employee'),
        fields: user.employeeId
          ? [
              {
                label: this.t('common.name'),
                value: user.employeeName || `#${user.employeeId}`,
                link: ['/private/employees', user.employeeId],
              },
              {
                label: this.t('users.detail.employeeNumber'),
                value: user.employeeNumber,
              },
              {
                label: this.t('users.columns.department'),
                value: user.departmentName,
              },
              {
                label: this.t('users.detail.position'),
                value: user.positionName,
              },
            ]
          : [],
        emptyText: this.t('users.detail.noEmployee'),
      },
    ];
  });

  save(values: FormValues): void {
    const user = this.state.item()!;
    const text = (key: string) => String(values[key] ?? '');
    // The API returns one full name: only a changed one may be split and saved
    const before = getUserValues(user);
    const namesChanged =
      !!text('firstName') &&
      (text('firstName') !== before['firstName'] ||
        text('lastName') !== before['lastName']);
    this.saveState.save(
      this.userService.updateUser(user.userId, {
        username: text('username'),
        email: text('email'),
        phoneNumber: text('phoneNumber'), // Empty removes the number
        role: this.isAdmin ? text('role') : undefined,
        employeeId: this.isAdmin
          ? Number(values['employeeId'] ?? 0)
          : undefined,
        firstName: namesChanged ? text('firstName') : undefined,
        lastName: namesChanged ? text('lastName') : undefined,
      }),
      text('username'),
      () => {
        this.state.editing.set(false);
        this.state.load();
        this.userUpdated.emit();
      }
    );
  }

  private resetTwoFactor(): void {
    const user = this.state.item()!;
    this.dialogService
      .confirm({
        title: this.t('security.reset.title'),
        message: this.t('security.reset.message', { name: user.username }),
        confirmText: this.t('security.reset.button'),
        cancelText: this.t('common.cancel'),
        confirmVariant: 'danger',
        icon: 'lock_reset',
      })
      .pipe(take(1), filter(Boolean))
      .subscribe(() =>
        this.saveState.save(
          this.twoFactorService.reset(user.userId),
          user.username,
          () => this.state.load()
        )
      );
  }

  /** Same rule as the API: a manager edits only users and the own account */
  private mayEdit(user: UserWithEmployee): boolean {
    return (
      this.isAdmin || user.role === 'User' || String(user.userId) === this.ownId
    );
  }
}
