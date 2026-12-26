// Path: GeneralWebApi/Frontend/general-frontend/src/app/features/contract-templates/template-form.ts
import { FormConfig, FormValues } from '../../Shared/components/base';
import { Translator } from '../../Shared/utils/translator';
import {
  CONTRACT_TEMPLATE_CATEGORIES,
  ContractTemplate,
  CreateContractTemplateRequest,
} from 'app/contracts/contract-templates/contract-template.model';
import { CONTRACT_TYPES } from 'app/contracts/contracts/contract.model';
import { getContractTypeLabelKey } from '../contracts/contract-status';

/** Translation key of a category. Unknown values are shown as they are. */
export function getCategoryLabelKey(category?: string | null): string {
  return CONTRACT_TEMPLATE_CATEGORIES.some(known => known === category)
    ? `contractTemplates.categories.${category}`
    : (category ?? '');
}

/**
 * Form to add a contract template, or to edit the given one
 */
export function getTemplateForm(
  t: Translator,
  template?: ContractTemplate | null
): FormConfig {
  const field = (key: string) => t(`contractTemplates.form.${key}`);
  const withCurrent = (values: readonly string[], current?: string | null) => [
    ...new Set([...values, ...(current ? [current] : [])]),
  ];
  // Stored as JSON, which is easy to get wrong
  const json =
    (isValid: (value: unknown) => boolean, error: string) =>
    (value: unknown) => {
      if (!value) return null;
      try {
        return isValid(JSON.parse(String(value))) ? null : field(error);
      } catch {
        return field(error);
      }
    };

  return {
    sections: ['template', 'content', 'settings'].map((key, order) => ({
      key,
      title: field(key),
      description: field(`${key}Description`),
      order,
    })),
    fields: [
      {
        key: 'name',
        type: 'input',
        label: t('common.name'),
        required: true,
        maxLength: 200,
        section: 'template',
        colSpan: 2,
      },
      {
        key: 'contractType',
        type: 'select',
        label: t('contracts.columns.contractType'),
        required: true,
        options: withCurrent(
          CONTRACT_TYPES.map(({ value }) => value),
          template?.contractType
        ).map(value => ({ value, label: t(getContractTypeLabelKey(value)) })),
        section: 'template',
      },
      {
        key: 'category',
        type: 'select',
        label: t('contractTemplates.columns.category'),
        options: [
          { value: null, label: field('noCategory') },
          ...withCurrent(CONTRACT_TEMPLATE_CATEGORIES, template?.category).map(
            value => ({ value, label: t(getCategoryLabelKey(value)) })
          ),
        ],
        section: 'template',
      },
      {
        key: 'description',
        type: 'textarea',
        label: t('common.description'),
        maxLength: 1000,
        section: 'template',
        colSpan: 2,
      },
      {
        key: 'templateContent',
        type: 'textarea',
        label: field('text'),
        required: true,
        rows: 10,
        section: 'content',
        colSpan: 2,
      },
      {
        key: 'variables',
        type: 'textarea',
        label: field('variables'),
        placeholder: '{"employeeName":"string","position":"string"}',
        maxLength: 4000,
        rows: 3,
        validator: json(
          value =>
            typeof value === 'object' && !!value && !Array.isArray(value),
          'variablesInvalid'
        ),
        section: 'content',
        colSpan: 2,
      },
      {
        key: 'legalRequirements',
        type: 'textarea',
        label: field('legalRequirements'),
        maxLength: 2000,
        section: 'content',
        colSpan: 2,
      },
      {
        key: 'tags',
        type: 'input',
        label: field('tags'),
        placeholder: field('tagsHint'),
        maxLength: 1500,
        section: 'settings',
        colSpan: 2,
      },
      {
        key: 'isActive',
        type: 'checkbox',
        label: field('isActive'),
        section: 'settings',
        colSpan: 2,
      },
      {
        key: 'isDefault',
        type: 'checkbox',
        label: field('isDefault'),
        section: 'settings',
        colSpan: 2,
      },
    ],
    submitButtonText: t('contractTemplates.tabs.add'),
  };
}

export function getTemplateValues(
  template?: ContractTemplate | null
): FormValues {
  return {
    name: template?.name ?? '',
    description: template?.description ?? '',
    contractType: template?.contractType ?? 'Indefinite',
    category: template ? template.category : 'Employment',
    templateContent: template?.templateContent ?? '',
    variables: template?.variables === '{}' ? '' : (template?.variables ?? ''),
    legalRequirements: template?.legalRequirements ?? '',
    tags: getTags(template?.tags).join(', '),
    isActive: template?.isActive ?? true,
    isDefault: template?.isDefault ?? false,
  };
}

/** @param template the one being edited, null for a new one */
export function toTemplateRequest(
  values: FormValues,
  template?: ContractTemplate | null
): CreateContractTemplateRequest {
  const text = (key: string) => String(values[key] ?? '');
  const tags = text('tags')
    .split(',')
    .map(tag => tag.trim())
    .filter(Boolean);
  return {
    name: text('name'),
    description: text('description'),
    contractType: text('contractType'),
    templateContent: text('templateContent'),
    variables: text('variables') || '{}',
    category: text('category') || undefined,
    isActive: !!values['isActive'],
    isDefault: !!values['isDefault'],
    tags: tags.length ? JSON.stringify(tags) : undefined,
    legalRequirements: text('legalRequirements') || undefined,
    approvalWorkflow: template?.approvalWorkflow ?? undefined,
  };
}

/** Stored as ["a","b"]. Other text is one tag, so that it is not lost. */
export function getTags(tags?: string | null): string[] {
  if (!tags) return [];
  try {
    const parsed: unknown = JSON.parse(tags);
    return Array.isArray(parsed) ? parsed.map(String) : [tags];
  } catch {
    return [tags];
  }
}
