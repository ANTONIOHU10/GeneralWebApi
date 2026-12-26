// Path: GeneralWebApi/Frontend/general-frontend/src/app/features/contract-templates/contract-template-detail/contract-template-detail.component.ts
import { Component, computed, inject, input, output } from '@angular/core';
import {
  BaseDetailComponent,
  DetailField,
  DetailSection,
  FormValues,
} from '../../../Shared/components/base';
import { DetailState } from '../../../Shared/utils/detail-state';
import { SaveState } from '../../../Shared/utils/save-state';
import { createTranslator } from '../../../Shared/utils/translator';
import { AuthService } from '@core/services/auth.service';
import { ContractTemplateService } from '@core/services/contract-template.service';
import { LocaleService } from '@core/services/locale.service';
import { asUtc } from '@core/utils/date.util';
import { ContractTemplate } from 'app/contracts/contract-templates/contract-template.model';
import { getContractTypeLabelKey } from '../../contracts/contract-status';
import {
  getCategoryLabelKey,
  getTags,
  getTemplateForm,
  getTemplateValues,
  toTemplateRequest,
} from '../template-form';

/**
 * Panel of one contract template beside the list: its details, or the form to
 * edit it
 */
@Component({
  selector: 'app-contract-template-detail',
  standalone: true,
  imports: [BaseDetailComponent],
  template: `
    <app-base-detail
      [isOpen]="templateId() !== null"
      [title]="state.item()?.name ?? ''"
      [subtitle]="subtitle()"
      [sections]="sections()"
      [loading]="state.loading()"
      [error]="state.error()"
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
export class ContractTemplateDetailComponent {
  private templateService = inject(ContractTemplateService);
  private localeService = inject(LocaleService);
  private t = createTranslator();

  /** The panel is open while this is set */
  templateId = input<string | null>(null);
  startWithEdit = input(false);

  closeEvent = output<void>();
  templateUpdated = output<void>();

  // Same rule as the API
  readonly canEdit = inject(AuthService)
    .getRolesFromToken()
    .some(role => role === 'Admin' || role === 'Manager');

  readonly saveState = new SaveState();
  readonly state = new DetailState<ContractTemplate>({
    id: this.templateId,
    find: id => this.templateService.getContractTemplateById(Number(id)),
    startWithEdit: this.startWithEdit,
    canEdit: () => this.canEdit,
  });

  subtitle = computed(() => {
    const template = this.state.item();
    return template
      ? this.t('contractTemplates.version', { version: template.version })
      : '';
  });
  editTitle = computed(() => this.t('contractTemplates.detail.title.edit'));
  formData = computed(() => getTemplateValues(this.state.item()));
  formConfig = computed(() => ({
    ...getTemplateForm(this.t, this.state.item()),
    showButtons: false,
  }));

  sections = computed<DetailSection[]>(() => {
    const template = this.state.item();
    if (!template) return [];
    const day = (date: string) => this.localeService.formatLongDay(asUtc(date));
    const text = (key: string, value?: string | null): DetailField[] =>
      value && value !== '{}'
        ? [
            {
              label: this.t(`contractTemplates.form.${key}`),
              value,
              type: 'block',
            },
          ]
        : [];
    return [
      {
        title: this.t('common.details'),
        fields: [
          {
            label: this.t('common.status'),
            value: this.t(
              `contractTemplates.status.${template.isActive ? 'active' : 'inactive'}`
            ),
            type: 'badge',
            badgeVariant: template.isActive ? 'success' : 'secondary',
          },
          {
            label: this.t('contractTemplates.columns.default'),
            value: this.t(template.isDefault ? 'common.yes' : 'common.no'),
          },
          {
            label: this.t('common.type'),
            value: this.t(getContractTypeLabelKey(template.contractType)),
          },
          {
            label: this.t('contractTemplates.columns.category'),
            value: template.category
              ? this.t(getCategoryLabelKey(template.category))
              : null,
          },
          {
            label: this.t('contractTemplates.columns.usageCount'),
            value: this.t('contractTemplates.usedTimes', {
              count: this.localeService.formatNumber(template.usageCount),
            }),
          },
          {
            label: this.t('common.description'),
            value: template.description,
          },
          {
            label: this.t('contractTemplates.form.tags'),
            value: getTags(template.tags).join(', '),
          },
          {
            label: this.t('common.created'),
            value: day(template.createdAt),
          },
          {
            label: this.t('common.updated'),
            value: template.updatedAt ? day(template.updatedAt) : null,
          },
        ],
      },
      {
        title: this.t('contractTemplates.form.content'),
        fields: [
          ...text('text', template.templateContent),
          ...text('variables', template.variables),
          ...text('legalRequirements', template.legalRequirements),
        ],
      },
    ];
  });

  save(values: FormValues): void {
    const template = this.state.item()!;
    const request = toTemplateRequest(values, template);
    this.saveState.save(
      this.templateService.updateContractTemplate(template.id, request),
      request.name,
      () => {
        this.state.editing.set(false);
        this.state.load();
        this.templateUpdated.emit();
      }
    );
  }
}
