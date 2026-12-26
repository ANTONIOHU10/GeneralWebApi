// Path: GeneralWebApi/Frontend/general-frontend/src/app/features/audit-logs/audit-log-detail/audit-log-detail.component.ts
import { Component, computed, inject, input, output } from '@angular/core';
import {
  BaseDetailComponent,
  DetailField,
  DetailSection,
} from '../../../Shared/components/base';
import { DetailState } from '../../../Shared/utils/detail-state';
import { createTranslator } from '../../../Shared/utils/translator';
import {
  AuditLogService,
  BackendAuditLog,
} from '@core/services/audit-log.service';
import { LocaleService } from '@core/services/locale.service';
import { asUtc } from '@core/utils/date.util';
import {
  getEventDetails,
  getEventText,
  getIpAddress,
  getModuleText,
  getSeverityText,
  getSeverityVariant,
} from '../audit-log-text';

/**
 * Panel of one entry of the audit log beside the list
 */
@Component({
  selector: 'app-audit-log-detail',
  standalone: true,
  imports: [BaseDetailComponent],
  template: `
    <app-base-detail
      [isOpen]="logId() !== null"
      [title]="title()"
      [subtitle]="subtitle()"
      [sections]="sections()"
      [loading]="state.loading()"
      [error]="state.error()"
      (retry)="state.load()"
      (closeEvent)="closeEvent.emit()"
    ></app-base-detail>
  `,
})
export class AuditLogDetailComponent {
  private auditLogService = inject(AuditLogService);
  private localeService = inject(LocaleService);
  private t = createTranslator();

  /** The panel is open while this is set */
  logId = input<string | null>(null);
  closeEvent = output<void>();

  readonly state = new DetailState<BackendAuditLog>({
    id: this.logId,
    find: id => this.auditLogService.getAuditLog(Number(id)),
  });

  title = computed(() => {
    const log = this.state.item();
    return log ? getEventText(this.t, log) : '';
  });
  subtitle = computed(() => {
    const log = this.state.item();
    return log ? getEventDetails(this.t, log) : '';
  });

  sections = computed<DetailSection[]>(() => {
    const log = this.state.item();
    if (!log) return [];
    const text = (key: string) => this.t(`auditLogs.${key}`);
    const values = (key: string, json?: string | null): DetailField[] =>
      json
        ? [{ label: text(key), value: formatJson(json), type: 'code-block' }]
        : [];
    const changes = [
      ...values('oldValues', log.oldValues),
      ...values('newValues', log.newValues),
    ];
    return [
      {
        title: this.t('common.details'),
        fields: [
          {
            label: this.t('common.time'),
            value: this.localeService.formatDateTime(asUtc(log.createdAt)),
          },
          {
            label: text('severity'),
            value: getSeverityText(this.t, log.severity),
            type: 'badge',
            badgeVariant: getSeverityVariant(log.severity),
          },
          { label: text('user'), value: log.userName },
          {
            label: text('module'),
            value: getModuleText(this.t, log.category),
          },
          { label: text('ipAddress'), value: getIpAddress(log), type: 'code' },
        ],
      },
      {
        title: text('request'),
        fields: [
          {
            label: text('path'),
            value: `${log.httpMethod} ${log.requestPath}`,
            type: 'code',
          },
          {
            label: text('duration'),
            value: log.durationMs == null ? null : `${log.durationMs} ms`,
          },
          { label: text('browser'), value: log.userAgent },
          { label: this.t('common.description'), value: log.details },
        ],
      },
      ...(changes.length ? [{ title: text('data'), fields: changes }] : []),
    ];
  });
}

function formatJson(json: string): string {
  try {
    return JSON.stringify(JSON.parse(json), null, 2);
  } catch {
    return json; // Long values are stored cut off
  }
}
