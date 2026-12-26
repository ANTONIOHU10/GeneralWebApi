// Path: GeneralWebApi/Frontend/general-frontend/src/app/features/positions/add-position/add-position.component.ts
import { Component, computed, inject, output, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { BaseFormComponent, FormValues } from '../../../Shared/components/base';
import {
  FormOptionsService,
  OperationNotificationService,
} from '../../../Shared/services';
import { operationDone } from '../../../Shared/utils/operation-done';
import { createTranslator } from '../../../Shared/utils/translator';
import { PositionFacade } from '@store/position/position.facade';
import {
  getPositionForm,
  getPositionValues,
  toPosition,
} from '../position-form';

@Component({
  selector: 'app-add-position',
  standalone: true,
  imports: [BaseFormComponent],
  template: `
    <app-base-form
      [config]="formConfig()"
      [formData]="formData"
      [loading]="saving()"
      (formSubmit)="save($event)"
      (formCancel)="cancelled.emit()"
    ></app-base-form>
  `,
})
export class AddPositionComponent {
  private positionFacade = inject(PositionFacade);
  private operationNotification = inject(OperationNotificationService);
  private formOptions = inject(FormOptionsService);
  private t = createTranslator();

  positionCreated = output<void>();
  cancelled = output<void>();

  readonly formData = getPositionValues();
  formConfig = computed(() => getPositionForm(this.t, this.formOptions));
  saving = signal(false);

  constructor() {
    operationDone(this.positionFacade, 'create')
      .pipe(takeUntilDestroyed())
      .subscribe(error => {
        this.saving.set(false);
        if (error) this.positionFacade.clearError();
        else this.positionCreated.emit();
      });
  }

  save(values: FormValues): void {
    this.saving.set(true);
    this.operationNotification.trackOperation({
      type: 'create',
      employeeName: String(values['title']),
    });
    this.positionFacade.createPosition(toPosition(values));
  }
}
