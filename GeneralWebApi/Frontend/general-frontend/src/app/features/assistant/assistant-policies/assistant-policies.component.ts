// Path: GeneralWebApi/Frontend/general-frontend/src/app/features/assistant/assistant-policies/assistant-policies.component.ts
import {
  ChangeDetectionStrategy,
  Component,
  DestroyRef,
  ElementRef,
  computed,
  inject,
  signal,
} from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { FormsModule } from '@angular/forms';
import { filter, take } from 'rxjs';
import {
  BaseButtonComponent,
  BaseDatepickerComponent,
  BaseErrorComponent,
  BaseInputComponent,
  BaseSelectComponent,
  BaseTextareaComponent,
  SelectOption,
} from '../../../Shared/components/base';
import { DialogService, NotificationService } from '../../../Shared/services';
import { SaveState } from '../../../Shared/utils/save-state';
import { createTranslator } from '../../../Shared/utils/translator';
import { LocaleService } from '@core/services/locale.service';
import { PolicyService } from '@core/services/policy.service';
import {
  PolicyAccess,
  PolicyRow,
  SavePolicy,
} from 'app/contracts/policies/policy.model';
import { readPolicyFile } from './policy-file';

/** Without an access, which the admin has to choose */
type Draft = Omit<SavePolicy, 'access'> & {
  id: number | null;
  access: PolicyAccess | null;
};

/** The policies from which the assistant answers. A change counts from the next question. */
@Component({
  selector: 'app-assistant-policies',
  standalone: true,
  imports: [
    FormsModule,
    BaseButtonComponent,
    BaseDatepickerComponent,
    BaseErrorComponent,
    BaseInputComponent,
    BaseSelectComponent,
    BaseTextareaComponent,
  ],
  templateUrl: './assistant-policies.component.html',
  styleUrl: './assistant-policies.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class AssistantPoliciesComponent {
  private policyService = inject(PolicyService);
  private dialogService = inject(DialogService);
  private notificationService = inject(NotificationService);
  private locale = inject(LocaleService);
  private destroyRef = inject(DestroyRef);
  private element = inject<ElementRef<HTMLElement>>(ElementRef);
  protected t = createTranslator();

  // Same limits as the API
  readonly maxTitle = 200;
  readonly maxText = 100_000;
  readonly state = new SaveState();
  policies = signal<PolicyRow[] | null>(null);
  failed = signal(false);
  draft = signal<Draft | null>(null);

  accessOptions = computed<SelectOption[]>(() =>
    (['all', 'manager'] as const).map(value => ({
      value,
      label: this.t('assistant.policies.accesses.' + value),
    }))
  );
  canSave = computed(() => {
    const draft = this.draft();
    return (
      !!draft?.title.trim() &&
      !!draft.text.trim() &&
      !!draft.access &&
      !this.state.saving()
    );
  });

  constructor() {
    this.load();
  }

  load(): void {
    this.failed.set(false);
    this.policyService
      .getAll()
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: policies => this.policies.set(policies),
        error: () => this.failed.set(true),
      });
  }

  describe(policy: PolicyRow): string {
    const parts = [
      this.t('assistant.policies.accesses.' + policy.access),
      this.t('assistant.policies.passages', { count: policy.passages }),
    ];
    if (policy.validUntil)
      parts.push(
        this.t('assistant.policies.until', {
          date: this.locale.formatDate(policy.validUntil),
        })
      );
    return parts.join(' · ');
  }

  add(values: Partial<SavePolicy> = {}): void {
    this.show({
      id: null,
      title: '',
      access: null,
      validUntil: null,
      text: '',
      version: 0,
      ...values,
    });
  }

  async choose(picker: HTMLInputElement): Promise<void> {
    const file = picker.files?.[0];
    picker.value = ''; // The same file can be chosen again
    if (!file) return;
    const values = readPolicyFile(file.name, await file.text());
    // A Word or PDF file with another name has characters that no text has
    if (values.text!.length > this.maxText || values.text!.includes('\0')) {
      this.notificationService.error(
        this.t('assistant.policies.notReadable'),
        file.name,
        { duration: 5000 }
      );
      return;
    }
    this.add({ ...values, title: values.title!.slice(0, this.maxTitle) });
  }

  edit({ id }: PolicyRow): void {
    this.policyService
      .getOne(id)
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: ({ title, access, validUntil, text, version }) =>
          this.show({ id, title, access, validUntil, text, version }),
        error: () =>
          this.notificationService.error(
            this.t('assistant.policies.failed'),
            '',
            { duration: 5000 }
          ),
      });
  }

  change(values: Partial<Draft>): void {
    this.draft.update(draft => draft && { ...draft, ...values });
  }

  save(): void {
    if (!this.canSave()) return;
    const { id, ...values } = this.draft()!;
    this.state.save(
      this.policyService.save(id, {
        ...(values as SavePolicy),
        validUntil: values.validUntil || null,
      }),
      values.title,
      () => {
        this.draft.set(null);
        this.load();
      }
    );
  }

  remove(policy: PolicyRow): void {
    this.dialogService
      .confirm({
        title: this.t('assistant.policies.removeTitle', {
          title: policy.title,
        }),
        message: this.t('assistant.policies.removeMessage'),
        confirmText: this.t('common.delete'),
        cancelText: this.t('common.cancel'),
      })
      .pipe(take(1), filter(Boolean), takeUntilDestroyed(this.destroyRef))
      .subscribe(() =>
        this.state.save(
          this.policyService.remove(policy.id),
          policy.title,
          () => this.load()
        )
      );
  }

  private show(draft: Draft): void {
    this.draft.set(draft);
    this.element.nativeElement.scrollIntoView?.({ block: 'start' });
  }
}
