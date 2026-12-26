// Path: GeneralWebApi/Frontend/general-frontend/src/app/features/contracts/approval-fields.ts
import { FormField, FormValues } from '../../Shared/components/base';
import { FormOptionsService } from '../../Shared/services';
import { Translator } from '../../Shared/utils/translator';
import { ApprovalStepRequest } from 'app/contracts/contract-approvals/contract-approval.model';

export type ApprovalFlow = 'standard' | 'custom' | 'none';

/**
 * Fields to choose who approves a contract
 */
export function getApprovalFields(
  t: Translator,
  formOptions: FormOptionsService,
  flows: ApprovalFlow[],
  section: string
): FormField[] {
  const text = (key: string) => t(`contracts.approvalForm.${key}`);
  const isCustom = ({ flow }: FormValues) => flow === 'custom';

  return [
    {
      key: 'flow',
      type: 'radio',
      label: '',
      radioOptions: flows.map(flow => ({
        value: flow,
        label: text(`${flow}.label`),
        description: text(`${flow}.description`),
      })),
      section,
      colSpan: 2,
    },
    {
      key: 'firstApprover',
      type: 'select',
      label: text('firstApprover'),
      required: true,
      loadOptions: formOptions.approvers(),
      visibleWhen: isCustom,
      section,
    },
    {
      key: 'secondApprover',
      type: 'select',
      label: text('secondApprover'),
      loadOptions: formOptions.approvers(),
      validator: (value, { firstApprover }) =>
        value && value === firstApprover ? text('sameApprover') : null,
      visibleWhen: isCustom,
      section,
    },
    {
      key: 'comments',
      type: 'textarea',
      label: text('comments'),
      maxLength: 500,
      visibleWhen: ({ flow }) => flow !== 'none',
      section,
      colSpan: 2,
    },
  ];
}

/** Undefined for the standard steps, which the server adds */
export function toApprovalSteps(
  t: Translator,
  formOptions: FormOptionsService,
  { flow, firstApprover, secondApprover }: FormValues
): ApprovalStepRequest[] | undefined {
  if (flow !== 'custom') return undefined;
  return [firstApprover, secondApprover]
    .filter(Boolean)
    .map(String)
    .map((userId, index) => {
      const name = formOptions.getApproverName(userId);
      return {
        StepOrder: index + 1,
        StepName: t('contracts.approvalForm.stepName', { name }),
        ApproverUserId: userId,
        ApproverUserName: name,
        ApproverRole: null,
      };
    });
}

/** What happens after the form was sent */
export function getApprovalSteps(
  t: Translator,
  { flow, secondApprover }: FormValues
) {
  const text = (key: string) => t(`contracts.approvalForm.next.${key}`);
  switch (flow) {
    case 'standard':
      return [text('manager'), text('admin'), text('active')];
    case 'custom':
      return [
        text('first'),
        ...(secondApprover ? [text('second')] : []),
        text('active'),
      ];
    default:
      return [text('immediately')];
  }
}
