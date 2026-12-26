// Path: GeneralWebApi/Frontend/general-frontend/src/app/features/contracts/contract-status.ts
import { BadgeVariant } from '../../Shared/components/base';
import {
  CONTRACT_STATUSES,
  CONTRACT_TYPES,
} from 'app/contracts/contracts/contract.model';

/**
 * Badge variant of a contract status, the same in every contract view
 */
export function getContractStatusVariant(status?: string): BadgeVariant {
  switch (status?.toLowerCase()) {
    case 'active':
      return 'success';
    case 'pending':
      return 'warning';
    case 'terminated':
      return 'danger';
    default:
      return 'secondary';
  }
}

/**
 * Translation key of a contract status. Unknown values are shown as they are.
 */
export function getContractStatusLabelKey(status = ''): string {
  return CONTRACT_STATUSES.some(({ value }) => value === status)
    ? `contracts.status.${toKey(status)}`
    : status;
}

/**
 * Translation key of a contract type. Unknown values are shown as they are.
 */
export function getContractTypeLabelKey(type = ''): string {
  return CONTRACT_TYPES.some(({ value }) => value === type)
    ? `contracts.types.${toKey(type)}`
    : type;
}

function toKey(value: string): string {
  return value.charAt(0).toLowerCase() + value.slice(1);
}
