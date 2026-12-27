// Path: GeneralWebApi/Frontend/general-frontend/src/app/features/contracts/contract-files/contract-files.component.ts
import { Component, effect, inject, input, signal } from '@angular/core';
import { filter, finalize, switchMap, take } from 'rxjs/operators';
import { BaseButtonComponent } from '../../../Shared/components/base';
import {
  DialogService,
  NotificationService,
  UtilityService,
} from '../../../Shared/services';
import { createTranslator } from '../../../Shared/utils/translator';
import { TranslatePipe } from '@core/pipes/translate.pipe';
import { ContractService } from '@core/services/contract.service';
import { LocaleService } from '@core/services/locale.service';
import { asUtc } from '@core/utils/date.util';
import { ContractFile } from 'app/contracts/contracts/contract.model';

/** Same limit as the API */
const MAX_SIZE_MB = 10;

/**
 * The PDF files of a contract, with upload and download
 */
@Component({
  selector: 'app-contract-files',
  standalone: true,
  imports: [BaseButtonComponent, TranslatePipe],
  templateUrl: './contract-files.component.html',
  styleUrls: ['./contract-files.component.scss'],
})
export class ContractFilesComponent {
  private contractService = inject(ContractService);
  private dialogService = inject(DialogService);
  private notificationService = inject(NotificationService);
  private localeService = inject(LocaleService);
  private utilityService = inject(UtilityService);
  private t = createTranslator();

  contractId = input.required<string>();
  canAdd = input(false);
  canDelete = input(false);

  readonly maxSize = MAX_SIZE_MB;
  files = signal<ContractFile[] | null>(null);
  failed = signal(false);
  uploading = signal(false);

  constructor() {
    effect(onCleanup => {
      const id = this.contractId();
      this.files.set(null);
      this.failed.set(false);
      const request = this.contractService.getFiles(id).subscribe({
        next: files => this.files.set(files),
        error: () => this.failed.set(true),
      });
      onCleanup(() => request.unsubscribe());
    });
  }

  getDetails(file: ContractFile): string {
    const date = this.localeService.formatDay(asUtc(file.createdAt), 'long');
    return `${this.utilityService.formatFileSize(file.size)} · ${date}`;
  }

  upload(picker: HTMLInputElement): void {
    const file = picker.files?.[0];
    picker.value = ''; // The same file can be chosen again
    if (!file) return;

    if (!file.name.toLowerCase().endsWith('.pdf')) {
      this.showError('contracts.files.uploadFailed', 'contracts.files.notPdf');
      return;
    }
    if (file.size > MAX_SIZE_MB * 1024 * 1024) {
      this.showError(
        'contracts.files.uploadFailed',
        'contracts.files.tooLarge'
      );
      return;
    }

    this.uploading.set(true);
    this.contractService
      .addFile(this.contractId(), file)
      .pipe(finalize(() => this.uploading.set(false)))
      .subscribe({
        next: added => {
          this.files.update(files => [added, ...(files ?? [])]);
          this.notificationService.success(
            this.t('contracts.files.uploaded'),
            added.fileName,
            { duration: 3000 }
          );
        },
        error: error =>
          this.showError('contracts.files.uploadFailed', error.message),
      });
  }

  download(file: ContractFile): void {
    this.contractService.downloadFile(this.contractId(), file.id).subscribe({
      next: content => this.utilityService.downloadFile(content, file.fileName),
      error: () =>
        this.showError('contracts.files.downloadFailed', file.fileName),
    });
  }

  delete(file: ContractFile): void {
    this.dialogService
      .confirm({
        title: this.t('common.deleteConfirm.title'),
        message: this.t('contracts.files.deleteMessage', {
          name: file.fileName,
        }),
        confirmText: this.t('common.delete'),
        cancelText: this.t('common.cancel'),
        confirmVariant: 'danger',
        icon: 'warning',
      })
      .pipe(
        take(1),
        filter(Boolean),
        switchMap(() =>
          this.contractService.deleteFile(this.contractId(), file.id)
        )
      )
      .subscribe({
        next: () => {
          this.files.update(
            files => files?.filter(({ id }) => id !== file.id) ?? null
          );
          this.notificationService.success(
            this.t('common.deleted'),
            file.fileName,
            { duration: 3000 }
          );
        },
        error: error => this.showError('common.deleteFailed', error.message),
      });
  }

  /** @param message key of a text, or the message of the API */
  private showError(titleKey: string, message: string): void {
    this.notificationService.error(
      this.t(titleKey),
      this.t(message, { size: MAX_SIZE_MB }),
      { duration: 5000 }
    );
  }
}
