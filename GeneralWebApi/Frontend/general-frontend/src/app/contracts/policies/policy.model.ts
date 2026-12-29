export type PolicyAccess = 'all' | 'manager';

export interface PolicyRow {
  id: number;
  title: string;
  access: PolicyAccess;
  /** Last day of a version that was replaced */
  validUntil: string | null;
  /** In how many parts the search sees it */
  passages: number;
  changedAt: string;
}

export interface CompanyPolicy extends PolicyRow {
  text: string;
  version: number;
}

export type SavePolicy = Pick<
  CompanyPolicy,
  'title' | 'access' | 'validUntil' | 'text' | 'version'
>;
