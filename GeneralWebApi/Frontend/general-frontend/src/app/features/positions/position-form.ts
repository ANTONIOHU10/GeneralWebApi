// Path: GeneralWebApi/Frontend/general-frontend/src/app/features/positions/position-form.ts
import {
  FormConfig,
  FormValues,
  SelectOption,
} from '../../Shared/components/base';
import { FormOptionsService } from '../../Shared/services';
import { Translator } from '../../Shared/utils/translator';
import { Position } from 'app/contracts/positions/position.model';

/**
 * Form to add a position, or to edit the given one
 */
export function getPositionForm(
  t: Translator,
  formOptions: FormOptionsService,
  position?: Position | null
): FormConfig {
  const field = (key: string) => t(`positions.form.${key}`);
  const noParent = field('noParent');
  const current = (
    value?: number | null,
    label?: string | null
  ): SelectOption[] => (value ? [{ value, label: label || `#${value}` }] : []);

  return {
    sections: [
      {
        key: 'position',
        title: field('position'),
        description: field('positionDescription'),
        order: 0,
      },
      {
        key: 'salary',
        title: field('salary'),
        description: field('salaryDescription'),
        order: 1,
      },
    ],
    fields: [
      {
        key: 'title',
        type: 'input',
        label: field('title'),
        required: true,
        maxLength: 100,
        section: 'position',
        colSpan: 2,
      },
      {
        key: 'code',
        type: 'input',
        label: field('code'),
        required: true,
        maxLength: 20,
        validator: value =>
          !value || /^[A-Z0-9_-]+$/.test(String(value).trim())
            ? null
            : t('departments.detail.errors.codeInvalid'),
        section: 'position',
      },
      {
        key: 'level',
        type: 'number',
        label: field('level'),
        required: true,
        min: 1,
        step: 1,
        section: 'position',
      },
      {
        key: 'departmentId',
        type: 'select',
        label: field('department'),
        required: true,
        options: current(position?.departmentId, position?.departmentName),
        loadOptions: formOptions.departments(),
        section: 'position',
      },
      {
        key: 'parentPositionId',
        type: 'select',
        label: field('parentPosition'),
        options: [
          { value: null, label: noParent },
          ...current(position?.parentPositionId, position?.parentPositionTitle),
        ],
        loadOptions: formOptions.positions(noParent, position?.id),
        section: 'position',
      },
      {
        key: 'isManagement',
        type: 'checkbox',
        label: field('isManagement'),
        section: 'position',
        colSpan: 2,
      },
      {
        key: 'description',
        type: 'textarea',
        label: t('common.description'),
        maxLength: 500,
        section: 'position',
        colSpan: 2,
      },
      {
        key: 'minSalary',
        type: 'number',
        label: field('minSalary'),
        prefixText: '€',
        min: 0,
        section: 'salary',
      },
      {
        key: 'maxSalary',
        type: 'number',
        label: field('maxSalary'),
        prefixText: '€',
        min: 0,
        validator: (value, { minSalary }) =>
          value && minSalary && Number(value) <= Number(minSalary)
            ? field('maxSalaryTooLow')
            : null,
        section: 'salary',
      },
    ],
    submitButtonText: t('positions.tabs.add'),
  };
}

export function getPositionValues(position?: Position | null): FormValues {
  return {
    title: position?.title ?? '',
    code: position?.code ?? '',
    level: position?.level ?? 1,
    departmentId: position?.departmentId || null,
    parentPositionId: position?.parentPositionId ?? null,
    isManagement: position?.isManagement ?? false,
    description: position?.description ?? '',
    minSalary: position?.minSalary ?? null,
    maxSalary: position?.maxSalary ?? null,
  };
}

export function toPosition(values: FormValues): Omit<Position, 'id'> {
  return values as unknown as Omit<Position, 'id'>;
}
