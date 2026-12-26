import { Task } from 'app/contracts/tasks/task.model';

export const TASK_STATUSES: Task['status'][] = [
  'Pending',
  'InProgress',
  'Completed',
  'Cancelled',
];

// Most important first
export const TASK_PRIORITIES: Task['priority'][] = [
  'Urgent',
  'High',
  'Medium',
  'Low',
];
