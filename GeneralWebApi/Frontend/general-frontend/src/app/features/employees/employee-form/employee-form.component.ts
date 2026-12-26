// Path: GeneralWebApi/Frontend/general-frontend/src/app/features/employees/employee-form/employee-form.component.ts
import {
  Component,
  DestroyRef,
  computed,
  inject,
  input,
  output,
  signal,
} from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import {
  BaseAvatarComponent,
  BaseButtonComponent,
  BaseFormComponent,
  FormValues,
} from '../../../Shared/components/base';
import {
  FormOptionsService,
  NotificationService,
  OperationNotificationService,
} from '../../../Shared/services';
import { getInitials } from '../../../Shared/utils/initials';
import { operationDone } from '../../../Shared/utils/operation-done';
import { createTranslator } from '../../../Shared/utils/translator';
import { DocumentService } from '@core/services/document.service';
import { TranslatePipe } from '@core/pipes/translate.pipe';
import { EmployeeFacade } from '@store/employee/employee.facade';
import { Employee } from 'app/contracts/employees/employee.model';
import {
  getEmployeeForm,
  getEmployeeValues,
  toEmployee,
} from './employee-fields';

const MAX_PHOTO_SIZE = 5 * 1024 * 1024;

/**
 * Form to add an employee, or to edit the given one
 */
@Component({
  selector: 'app-employee-form',
  standalone: true,
  imports: [
    BaseAvatarComponent,
    BaseButtonComponent,
    BaseFormComponent,
    TranslatePipe,
  ],
  templateUrl: './employee-form.component.html',
  styleUrls: ['./employee-form.component.scss'],
})
export class EmployeeFormComponent {
  private employeeFacade = inject(EmployeeFacade);
  private documentService = inject(DocumentService);
  private operationNotification = inject(OperationNotificationService);
  private notificationService = inject(NotificationService);
  private formOptions = inject(FormOptionsService);
  private destroyRef = inject(DestroyRef);
  private t = createTranslator();

  employee = input<Employee | null>(null);

  saved = output<void>();
  cancelled = output<void>();

  formConfig = computed(() =>
    getEmployeeForm(this.t, this.formOptions, this.employee())
  );
  formData = computed(() => getEmployeeValues(this.employee()));
  initials = computed(() => {
    const employee = this.employee();
    return getInitials(`${employee?.firstName} ${employee?.lastName}`);
  });
  saving = signal(false);

  /** New photo, uploaded when the form is saved */
  photo = signal<File | null>(null);
  preview = signal('');

  constructor() {
    for (const operation of ['create', 'update'] as const) {
      operationDone(this.employeeFacade, operation)
        .pipe(takeUntilDestroyed())
        .subscribe(error => {
          if (!this.saving()) return;
          this.saving.set(false);
          if (error) this.employeeFacade.clearError();
          else this.saved.emit();
        });
    }
    this.destroyRef.onDestroy(() => this.clearPhoto());
  }

  save(values: FormValues): void {
    if (this.saving()) return;
    this.saving.set(true);

    const photo = this.photo();
    if (!photo) {
      this.send(toEmployee(values, this.employee()));
      return;
    }
    this.documentService
      .uploadFile(photo)
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: ({ id }) =>
          this.send({
            ...toEmployee(values, this.employee()),
            avatar: this.documentService.getFileDownloadUrl(id),
          }),
        error: error => {
          this.saving.set(false);
          this.showError('avatarUploadFailed', error.message);
        },
      });
  }

  choose(input: HTMLInputElement): void {
    const file = input.files?.[0];
    input.value = ''; // The same file can be chosen again
    if (!file) return;
    if (!file.type.startsWith('image/')) {
      this.showError('invalidImageType');
      return;
    }
    if (file.size > MAX_PHOTO_SIZE) {
      this.showError('imageTooLarge');
      return;
    }
    this.clearPhoto();
    this.photo.set(file);
    this.preview.set(URL.createObjectURL(file));
  }

  clearPhoto(): void {
    if (this.preview()) URL.revokeObjectURL(this.preview());
    this.photo.set(null);
    this.preview.set('');
  }

  private send(data: Omit<Employee, 'id'>): void {
    const employee = this.employee();
    this.operationNotification.trackOperation({
      type: employee ? 'update' : 'create',
      employeeName: `${data.firstName} ${data.lastName}`,
    });
    if (employee) this.employeeFacade.updateEmployee(employee.id, data);
    else this.employeeFacade.createEmployee(data);
  }

  private showError(key: string, message?: string): void {
    this.notificationService.error(
      this.t(`employees.detail.errors.${key}`),
      message || this.t(`employees.detail.errors.${key}Message`)
    );
  }
}
