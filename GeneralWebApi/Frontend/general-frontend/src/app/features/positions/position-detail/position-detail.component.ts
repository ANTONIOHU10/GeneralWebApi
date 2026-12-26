// Path: GeneralWebApi/Frontend/general-frontend/src/app/features/positions/position-detail/position-detail.component.ts
import {
  Component,
  computed,
  inject,
  input,
  output,
  signal,
} from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import {
  BaseDetailComponent,
  DetailSection,
  DropdownItem,
  FormValues,
} from '../../../Shared/components/base';
import {
  FormOptionsService,
  OperationNotificationService,
} from '../../../Shared/services';
import { DetailState } from '../../../Shared/utils/detail-state';
import { operationDone } from '../../../Shared/utils/operation-done';
import { createTranslator } from '../../../Shared/utils/translator';
import { AuthService } from '@core/services/auth.service';
import { LocaleService } from '@core/services/locale.service';
import { PositionService } from '@core/services/position.service';
import { asUtc } from '@core/utils/date.util';
import { PositionFacade } from '@store/position/position.facade';
import { Position } from 'app/contracts/positions/position.model';
import {
  getPositionForm,
  getPositionValues,
  toPosition,
} from '../position-form';
import { getRoleTypeLabelKey, getSalaryRange } from '../position-text';

/**
 * Panel of one position beside the list: its details, or the form to edit it
 */
@Component({
  selector: 'app-position-detail',
  standalone: true,
  imports: [BaseDetailComponent],
  template: `
    <app-base-detail
      [isOpen]="positionId() !== null"
      [title]="state.item()?.title ?? ''"
      [subtitle]="state.item()?.code ?? ''"
      [sections]="sections()"
      [loading]="state.loading()"
      [error]="state.error()"
      [canEdit]="canEdit"
      [menuItems]="menuItems()"
      [(editing)]="state.editing"
      [editTitle]="editTitle()"
      [formConfig]="formConfig()"
      [formData]="formData()"
      [saving]="saving()"
      (save)="save($event)"
      (retry)="state.load()"
      (closeEvent)="closeEvent.emit()"
    ></app-base-detail>
  `,
})
export class PositionDetailComponent {
  private positionFacade = inject(PositionFacade);
  private positionService = inject(PositionService);
  private operationNotification = inject(OperationNotificationService);
  private formOptions = inject(FormOptionsService);
  private localeService = inject(LocaleService);
  private t = createTranslator();

  /** The panel is open while this is set */
  positionId = input<string | null>(null);
  startWithEdit = input(false);

  closeEvent = output<void>();
  deletePosition = output<Position>();

  // Same rules as the API
  private roles = inject(AuthService).getRolesFromToken();
  readonly canDelete = this.roles.includes('Admin');
  readonly canEdit = this.canDelete || this.roles.includes('Manager');

  readonly state = new DetailState<Position>({
    id: this.positionId,
    find: id => this.positionService.getPositionById(id),
    startWithEdit: this.startWithEdit,
    canEdit: () => this.canEdit,
  });
  saving = signal(false);

  editTitle = computed(() => this.t('positions.detail.title.edit'));
  formData = computed(() => getPositionValues(this.state.item()));
  formConfig = computed(() => ({
    ...getPositionForm(this.t, this.formOptions, this.state.item()),
    showButtons: false,
  }));

  menuItems = computed<DropdownItem[]>(() =>
    this.canDelete
      ? [
          {
            label: this.t('common.delete'),
            icon: 'delete',
            danger: true,
            onClick: () => this.deletePosition.emit(this.state.item()!),
          },
        ]
      : []
  );

  sections = computed<DetailSection[]>(() => {
    const position = this.state.item();
    if (!position) return [];
    return [
      {
        title: this.t('common.details'),
        fields: [
          {
            label: this.t('positions.columns.department'),
            value: position.departmentName || `#${position.departmentId}`,
            link: '/private/departments',
            queryParams: { departmentId: position.departmentId },
          },
          {
            label: this.t('positions.columns.level'),
            value: position.level,
          },
          {
            label: this.t('positions.form.parentPosition'),
            value: position.parentPositionTitle,
            link: '/private/positions',
            queryParams: { positionId: position.parentPositionId },
          },
          {
            label: this.t('positions.columns.roleType'),
            value: this.t(getRoleTypeLabelKey(position.isManagement)),
          },
          {
            label: this.t('positions.columns.salaryRange'),
            value: getSalaryRange(position, this.localeService),
          },
          {
            label: this.t('common.description'),
            value: position.description,
          },
          {
            label: this.t('common.created'),
            value: position.createdAt
              ? this.localeService.formatLongDay(asUtc(position.createdAt))
              : null,
          },
        ],
      },
    ];
  });

  constructor() {
    operationDone(this.positionFacade, 'update')
      .pipe(takeUntilDestroyed())
      .subscribe(error => {
        this.saving.set(false);
        if (error) {
          // The list behind the panel is still right
          this.positionFacade.clearError();
          return;
        }
        this.state.editing.set(false);
        this.state.load();
        this.positionFacade.loadPositions();
      });
  }

  save(values: FormValues): void {
    this.saving.set(true);
    this.operationNotification.trackOperation({
      type: 'update',
      employeeName: String(values['title']),
    });
    this.positionFacade.updatePosition(
      this.state.item()!.id,
      toPosition(values)
    );
  }
}
