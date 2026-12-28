// Path: GeneralWebApi/Frontend/general-frontend/src/app/features/projects/project-status.ts
import { BadgeVariant } from '../../Shared/components/base';
import { ProjectStatus } from './project-values';

export const STATUS_VARIANTS: Record<ProjectStatus, BadgeVariant> = {
  planned: 'info',
  running: 'success',
  finished: 'secondary',
};
