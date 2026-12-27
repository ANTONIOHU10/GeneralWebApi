// Path: GeneralWebApi/Frontend/general-frontend/src/app/features/employee-documents/document-detail/document-detail.component.ts
import { Component, computed, inject, input, output } from '@angular/core';
import { filter, switchMap, take } from 'rxjs/operators';
import {
  BaseDetailComponent,
  DetailSection,
  DropdownItem,
  FormValues,
} from '../../../Shared/components/base';
import {
  DialogService,
  FormOptionsService,
  NotificationService,
} from '../../../Shared/services';
import { DetailState } from '../../../Shared/utils/detail-state';
import { SaveState } from '../../../Shared/utils/save-state';
import { createTranslator } from '../../../Shared/utils/translator';
import { AuthService } from '@core/services/auth.service';
import { EmployeeDocumentService } from '@core/services/employee-document.service';
import { LocaleService } from '@core/services/locale.service';
import { asUtc } from '@core/utils/date.util';
import { EmployeeDocument } from 'app/contracts/employee-documents/employee-document.model';
import {
  getDocumentDetails,
  getDocumentForm,
  getDocumentValues,
  getEmployeeName,
  toDocumentRequest,
} from '../document-fields';
import { DocumentKind, getValidity } from '../document-kinds';

/**
 * Panel of one document beside the list: its details, or the form to edit it
 */
@Component({
  selector: 'app-document-detail',
  standalone: true,
  imports: [BaseDetailComponent],
  template: `
    <app-base-detail
      [isOpen]="documentId() !== null"
      [title]="title()"
      [subtitle]="subtitle()"
      [sections]="sections()"
      [loading]="state.loading()"
      [error]="state.error()"
      [menuItems]="menuItems()"
      [canEdit]="canEdit"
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
export class DocumentDetailComponent {
  private documentService = inject(EmployeeDocumentService);
  private dialogService = inject(DialogService);
  private notificationService = inject(NotificationService);
  private localeService = inject(LocaleService);
  private employees = inject(FormOptionsService).employees();
  private t = createTranslator();

  kind = input.required<DocumentKind>();
  /** The panel is open while this is set */
  documentId = input<string | null>(null);
  startWithEdit = input(false);

  closeEvent = output<void>();
  /** Saved or deleted */
  changed = output<void>();

  // Same rules as the API
  private roles = inject(AuthService).getRolesFromToken();
  private canDelete = this.roles.includes('Admin');
  readonly canEdit = this.canDelete || this.roles.includes('Manager');

  readonly saveState = new SaveState();
  readonly state = new DetailState<EmployeeDocument>({
    id: this.documentId,
    find: id => this.documentService.getById(this.kind().endpoint, id),
    startWithEdit: this.startWithEdit,
    canEdit: () => this.canEdit,
  });

  title = computed(() => {
    const document = this.state.item();
    return document ? this.kind().getTitle(document, this.t) : '';
  });
  subtitle = computed(() => {
    const document = this.state.item();
    return document ? getEmployeeName(document) : '';
  });
  editTitle = computed(() =>
    this.t(`employeeDocuments.${this.kind().key}.edit`)
  );
  formData = computed(() => getDocumentValues(this.kind(), this.state.item()));
  formConfig = computed(() => ({
    ...getDocumentForm(this.kind(), this.t, this.employees, this.state.item()),
    summary: undefined,
    showButtons: false,
  }));

  menuItems = computed<DropdownItem[]>(() =>
    this.canDelete
      ? [
          {
            label: this.t('common.delete'),
            icon: 'delete',
            danger: true,
            onClick: () => this.delete(),
          },
        ]
      : []
  );

  sections = computed<DetailSection[]>(() => {
    const document = this.state.item();
    if (!document) return [];
    const kind = this.kind();
    const validity = getValidity(kind, document);
    const moment = (time?: string | null) =>
      time ? this.localeService.formatLongDay(asUtc(time)) : null;
    return [
      {
        title: this.t('common.details'),
        fields: [
          {
            label: this.t('employeeDocuments.employee'),
            value: getEmployeeName(document),
            link: ['/private/employees', document.employeeId],
          },
          ...(kind.expiry
            ? [
                {
                  label: this.t('common.status'),
                  value: this.t(`employeeDocuments.validity.${validity.key}`),
                  type: 'badge' as const,
                  badgeVariant: validity.variant,
                },
              ]
            : []),
          ...getDocumentDetails(kind, this.t, document, day =>
            this.localeService.formatDay(day, 'long')
          ),
          {
            label: this.t('common.created'),
            value: moment(document.createdAt),
          },
          {
            label: this.t('common.updated'),
            value: moment(document.updatedAt),
          },
        ],
      },
    ];
  });

  save(values: FormValues): void {
    this.saveState.save(
      this.documentService.update(
        this.kind().endpoint,
        this.state.item()!.id,
        toDocumentRequest(this.kind(), values)
      ),
      this.title(),
      () => {
        this.state.editing.set(false);
        this.state.load();
        this.changed.emit();
      }
    );
  }

  private delete(): void {
    const { id } = this.state.item()!;
    const name = this.title();
    this.dialogService
      .confirm({
        title: this.t('common.deleteConfirm.title'),
        message: this.t('employeeDocuments.deleteMessage', {
          title: name,
          name: this.subtitle(),
        }),
        confirmText: this.t('common.delete'),
        cancelText: this.t('common.cancel'),
        confirmVariant: 'danger',
        icon: 'warning',
      })
      .pipe(
        take(1),
        filter(Boolean),
        switchMap(() => this.documentService.remove(this.kind().endpoint, id))
      )
      .subscribe({
        next: () => {
          this.notificationService.success(this.t('common.deleted'), name, {
            duration: 3000,
          });
          this.changed.emit();
          this.closeEvent.emit();
        },
        error: error =>
          this.notificationService.error(
            this.t('common.deleteFailed'),
            error.message || name,
            { duration: 5000 }
          ),
      });
  }
}
