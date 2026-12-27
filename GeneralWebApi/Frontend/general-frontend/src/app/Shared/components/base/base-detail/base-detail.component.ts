// Path: GeneralWebApi/Frontend/general-frontend/src/app/Shared/components/base/base-detail/base-detail.component.ts
import { Component, input, model, output, viewChild } from '@angular/core';
import { Params, RouterModule } from '@angular/router';
import { TranslatePipe } from '@core/pipes/translate.pipe';
import {
  BadgeVariant,
  BaseBadgeComponent,
} from '../base-badge/base-badge.component';
import { BaseButtonComponent } from '../base-button/base-button.component';
import { BaseDrawerComponent } from '../base-drawer/base-drawer.component';
import {
  BaseDropdownComponent,
  DropdownItem,
} from '../base-dropdown/base-dropdown.component';
import { BaseErrorComponent } from '../base-error/base-error.component';
import {
  BaseFormComponent,
  FormConfig,
  FormValues,
} from '../base-form/base-form.component';
import { BaseLoadingComponent } from '../base-loading/base-loading.component';

export interface DetailField {
  label: string;
  value: string | number | null | undefined;
  /** 'block': long text below the label. 'code': fixed-width text. */
  type?: 'text' | 'badge' | 'code' | 'block' | 'code-block';
  badgeVariant?: BadgeVariant;
  link?: string | unknown[];
  queryParams?: Params;
  /** Address of another website */
  href?: string;
}

export interface DetailSection {
  title: string;
  fields: DetailField[];
  /** Shown when there are no fields */
  emptyText?: string;
}

/**
 * Panel beside a list with the details of one item, or the form to edit it.
 * More content can be put between the tags, it is shown below the sections.
 */
@Component({
  selector: 'app-base-detail',
  standalone: true,
  imports: [
    RouterModule,
    BaseBadgeComponent,
    BaseButtonComponent,
    BaseDrawerComponent,
    BaseDropdownComponent,
    BaseErrorComponent,
    BaseFormComponent,
    BaseLoadingComponent,
    TranslatePipe,
  ],
  templateUrl: './base-detail.component.html',
  styleUrls: ['./base-detail.component.scss'],
})
export class BaseDetailComponent {
  isOpen = input(false);
  title = input('');
  subtitle = input('');
  sections = input<DetailSection[]>([]);
  /** The item was not loaded yet */
  loading = input(false);
  error = input<string | null>(null);

  /** Items of the ••• menu */
  menuItems = input<DropdownItem[]>([]);
  canEdit = input(false);
  editing = model(false);
  editTitle = input('');
  formConfig = input<FormConfig>({ fields: [] });
  formData = input<FormValues>({});
  saving = input(false);

  closeEvent = output<void>();
  retry = output<void>();
  save = output<FormValues>();
  fieldChange = output<{ key: string; value: unknown }>();

  private form = viewChild(BaseFormComponent);

  /** Changes are not lost by a click beside the panel or by Escape */
  isChanged(): boolean {
    return this.form()?.isDirty() ?? false;
  }

  submit(): void {
    this.form()?.submit();
  }

  setFieldValue(key: string, value: unknown): void {
    this.form()?.setFieldValue(key, value);
  }
}
