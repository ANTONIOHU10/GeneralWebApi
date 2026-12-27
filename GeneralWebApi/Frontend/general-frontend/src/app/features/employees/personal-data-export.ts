import { inject, signal } from '@angular/core';
import { finalize } from 'rxjs/operators';
import { NotificationService, UtilityService } from '../../Shared/services';
import { createTranslator } from '../../Shared/utils/translator';
import { EmployeeService } from '@core/services/employee.service';

/**
 * Download of everything stored about an employee. Call it in an injection context
 */
export function createPersonalDataExport() {
  const employeeService = inject(EmployeeService);
  const notificationService = inject(NotificationService);
  const utilityService = inject(UtilityService);
  const t = createTranslator();
  const exporting = signal(false);

  return {
    exporting: exporting.asReadonly(),
    start(employeeId: string, name: string): void {
      if (exporting()) return;
      exporting.set(true);
      employeeService
        .exportPersonalData(employeeId)
        .pipe(finalize(() => exporting.set(false)))
        .subscribe({
          next: archive =>
            utilityService.downloadFile(
              archive,
              `${t('employees.personalData.fileName')} ${name}.zip`
            ),
          error: () =>
            notificationService.error(
              t('employees.personalData.failed'),
              t('employees.personalData.failedMessage'),
              { duration: 5000 }
            ),
        });
    },
  };
}
