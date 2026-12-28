import {
  ProjectAssignment,
  ProjectDetail,
} from 'app/contracts/projects/project.model';
import {
  checkAssignment,
  checkProject,
  getMonths,
  getStatus,
  toAssignment,
  toAssignmentDraft,
  toDraft,
  toProject,
} from './project-values';

const assignment: ProjectAssignment = {
  id: 3,
  employeeId: 7,
  employeeName: 'Anna Rossi',
  departmentName: null,
  percent: 60,
  startDate: '2026-12-01',
  endDate: '2027-01-31',
  expectedCost: 0,
  version: 2,
};

const project: ProjectDetail = {
  id: 1,
  name: 'Portal',
  startDate: '2026-11-16',
  endDate: '2027-02-15',
  budget: 1000,
  currency: 'EUR',
  employeeCount: 1,
  costSoFar: 0,
  expectedCost: 0,
  version: 4,
  monthsBegun: 2,
  contributionPercent: 30,
  salaries: [100, 200, 200, 0.1],
  contributions: [30, 60, 60, 0.2],
  benefits: [0, 50, 0, 0],
  assignments: [assignment],
};

describe('status of a project', () => {
  it.each([
    ['2026-11-15', 'planned'],
    ['2026-11-16', 'running'],
    ['2027-02-15', 'running'],
    ['2027-02-16', 'finished'],
  ])('is on %s %s', (today, status) => {
    expect(getStatus(project, today)).toBe(status);
  });
});

describe('months of a project', () => {
  it('go on in the next year and add up', () => {
    const months = getMonths(project);
    expect(months.map(m => [m.year, m.month])).toEqual([
      [2026, 10],
      [2026, 11],
      [2027, 0],
      [2027, 1],
    ]);
    expect(months.map(m => m.cost)).toEqual([130, 310, 260, 0.3]);
    expect(months.map(m => m.soFar)).toEqual([130, 440, 700, 700.3]);
    expect(months.map(m => m.isExpected)).toEqual([false, false, true, true]);
  });
});

describe('exact amounts of the months', () => {
  it('are rounded only after they are added up', () => {
    const third = [33.3333, 33.3333, 33.3333, 0];
    const none = [0, 0, 0, 0];
    const months = getMonths({
      ...project,
      salaries: third,
      contributions: none,
      benefits: none,
    });
    expect(months.map(m => m.soFar)).toEqual([33.33, 66.67, 100, 100]);
  });
});

describe('form of a project', () => {
  const check = (values: object, assignments = [assignment]) =>
    checkProject({ ...toDraft(project), ...values }, assignments);

  it('sends what was typed', () => {
    expect(check({})).toEqual({});
    expect(toProject({ ...toDraft(project), name: ' New ' }, 4)).toEqual({
      name: 'New',
      startDate: '2026-11-16',
      endDate: '2027-02-15',
      budget: 1000,
      version: 4,
    });
  });

  it('needs every field', () => {
    expect(Object.keys(checkProject(toDraft())).sort()).toEqual([
      'budget',
      'endDate',
      'name',
      'startDate',
    ]);
  });

  it('does not leave employees outside of the project', () => {
    expect(check({ startDate: '2026-12-02' })).toEqual({
      startDate: 'projects.errors.assigned',
    });
    expect(check({ endDate: '2027-01-30' })).toEqual({
      endDate: 'projects.errors.assigned',
    });
    expect(check({ endDate: '2027-01-30' }, [])).toEqual({});
  });

  it('lasts at most ten years', () => {
    expect(check({ endDate: '2036-11-15' })).toEqual({});
    expect(check({ endDate: '2036-11-16' })).toEqual({
      endDate: 'projects.errors.tooLong',
    });
    expect(check({ endDate: '2026-11-15' })).toEqual({
      endDate: 'projects.errors.end',
    });
  });
});

describe('form of an assignment', () => {
  it('begins with the days of the project', () => {
    const draft = toAssignmentDraft(project);
    expect(draft).toMatchObject({
      startDate: '2026-11-16',
      endDate: '2027-02-15',
    });
    expect(Object.keys(checkAssignment(draft, project))).toEqual([
      'employeeId',
      'percent',
    ]);
  });

  it.each([
    [{ percent: '0' }, 'percent'],
    [{ percent: '101' }, 'percent'],
    [{ percent: '33.3' }, 'percent'],
    [{ startDate: '2026-11-15' }, 'startDate'],
    [{ endDate: '2027-02-16' }, 'endDate'],
    [{ endDate: '2026-11-30' }, 'endDate'],
  ])('refuses %o', (values, field) => {
    const draft = { ...toAssignmentDraft(project, assignment), ...values };
    expect(Object.keys(checkAssignment(draft, project))).toEqual([field]);
  });

  it('sends the version that was read', () => {
    const draft = toAssignmentDraft(project, assignment);
    expect(checkAssignment(draft, project)).toEqual({});
    expect(toAssignment(draft, 1, 2)).toEqual({
      projectId: 1,
      employeeId: 7,
      percent: 60,
      startDate: '2026-12-01',
      endDate: '2027-01-31',
      version: 2,
    });
  });
});
