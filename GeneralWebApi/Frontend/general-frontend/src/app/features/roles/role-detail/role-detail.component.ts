// Path: GeneralWebApi/Frontend/general-frontend/src/app/features/roles/role-detail/role-detail.component.ts
import { Component, computed, inject, input, output } from '@angular/core';
import {
  BaseDetailComponent,
  DetailSection,
  DropdownItem,
  FormValues,
} from '../../../Shared/components/base';
import { DetailState } from '../../../Shared/utils/detail-state';
import { SaveState } from '../../../Shared/utils/save-state';
import { createTranslator } from '../../../Shared/utils/translator';
import { AuthService } from '@core/services/auth.service';
import { LocaleService } from '@core/services/locale.service';
import { PermissionService } from '@core/services/permission.service';
import { Role, RoleService } from '@core/services/role.service';
import { asUtc } from '@core/utils/date.util';
import { getRoleForm, getRoleValues, toRoleRequest } from '../role-form';

/**
 * Panel of one role beside the list: its details, or the form to edit it
 */
@Component({
  selector: 'app-role-detail',
  standalone: true,
  imports: [BaseDetailComponent],
  template: `
    <app-base-detail
      [isOpen]="roleId() !== null"
      [title]="state.item()?.name ?? ''"
      [sections]="sections()"
      [loading]="state.loading()"
      [error]="state.error()"
      [canEdit]="canEdit"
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
export class RoleDetailComponent {
  private roleService = inject(RoleService);
  private permissionService = inject(PermissionService);
  private localeService = inject(LocaleService);
  private t = createTranslator();

  /** The panel is open while this is set */
  roleId = input<string | null>(null);
  startWithEdit = input(false);

  closeEvent = output<void>();
  roleUpdated = output<void>();
  deleteRole = output<Role>();

  // Same rule as the API
  readonly canEdit = inject(AuthService).getRolesFromToken().includes('Admin');

  readonly saveState = new SaveState();
  readonly state = new DetailState<Role>({
    id: this.roleId,
    find: id => this.roleService.getRole(Number(id)),
    startWithEdit: this.startWithEdit,
    canEdit: () => this.canEdit,
  });

  editTitle = computed(() => this.t('roles.detail.title.edit'));
  formData = computed(() => getRoleValues(this.state.item()));
  formConfig = computed(() => ({
    ...getRoleForm(this.t, this.permissionService, this.state.item()),
    showButtons: false,
  }));

  menuItems = computed<DropdownItem[]>(() =>
    this.canEdit
      ? [
          {
            label: this.t('common.delete'),
            icon: 'delete',
            danger: true,
            onClick: () => this.deleteRole.emit(this.state.item()!),
          },
        ]
      : []
  );

  sections = computed<DetailSection[]>(() => {
    const role = this.state.item();
    if (!role) return [];
    return [
      {
        title: this.t('common.details'),
        fields: [
          { label: this.t('common.description'), value: role.description },
          { label: this.t('roles.columns.users'), value: role.employeeCount },
          {
            label: this.t('common.created'),
            value: this.localeService.formatLongDay(asUtc(role.createdAt)),
          },
          {
            label: this.t('common.updated'),
            value: role.updatedAt
              ? this.localeService.formatLongDay(asUtc(role.updatedAt))
              : null,
          },
        ],
      },
      {
        title: this.t('roles.form.permissions'),
        fields: role.permissions.map(({ name, description }) => ({
          label: name,
          value: description,
        })),
        emptyText: this.t('roles.detail.noPermissions'),
      },
    ];
  });

  save(values: FormValues): void {
    const role = toRoleRequest(values);
    this.saveState.save(
      this.roleService.updateRole(this.state.item()!.id, role),
      role.name,
      () => {
        this.state.editing.set(false);
        this.state.load();
        this.roleUpdated.emit();
      }
    );
  }
}
