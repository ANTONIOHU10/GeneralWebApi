import { ContractApproval } from 'app/contracts/contract-approvals/contract-approval.model';
import { asUtc, getDaysPast } from '@core/utils/date.util';
import { getFinishedSteps } from '../contract-approvals/approval-status';

/**
 * An approval that waits for the current user
 */
export interface Approval {
  id: number;
  contractId: number;
  employeeName: string;
  contractType?: string;
  stepName: string;
  finishedSteps: number;
  totalSteps: number;
  requestedAt: string;
  dueDate: string | null;
  daysLate: number | null; // Negative: days left
}

export function toApproval(contractApproval: ContractApproval): Approval {
  const currentStep = contractApproval.approvalSteps.find(
    step =>
      step.status === 'Pending' &&
      step.stepOrder === contractApproval.currentApprovalLevel
  );
  const dueDate = currentStep?.dueDate ? asUtc(currentStep.dueDate) : null;

  return {
    id: contractApproval.id,
    contractId: contractApproval.contractId,
    employeeName:
      contractApproval.contractEmployeeName ||
      `#${contractApproval.contractId}`,
    contractType: contractApproval.contractType,
    stepName: currentStep?.stepName || currentStep?.approverRole || '',
    finishedSteps: getFinishedSteps(contractApproval),
    totalSteps: contractApproval.maxApprovalLevel,
    requestedAt: contractApproval.requestedAt,
    dueDate,
    daysLate: dueDate ? getDaysPast(dueDate) : null,
  };
}
