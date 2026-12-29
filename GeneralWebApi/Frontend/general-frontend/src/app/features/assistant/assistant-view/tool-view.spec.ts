import { TestBed } from '@angular/core/testing';
import { LocaleService } from '@core/services/locale.service';
import { AssistantToolResult } from 'app/contracts/assistant/assistant.model';
import { WorkforceTrend } from 'app/contracts/employees/workforce-trend.model';
import { ToolView, getToolView, getYear } from './tool-view';

/** 36 months with one hire each, from the given one */
const trend = (firstYear: number, firstMonth: number): WorkforceTrend =>
  ({
    firstYear,
    firstMonth,
    groups: [
      {
        headcount: Array.from({ length: 37 }, (_, i) => 100 + i),
        hires: Array(36).fill(1),
        leavers: Array(36).fill(0),
      },
    ],
  }) as unknown as WorkforceTrend;

describe('getYear', () => {
  it('takes the months of the year that have begun', () => {
    // March 2024 to February 2027
    expect(getYear(trend(2024, 3), 2026)).toEqual(
      Array.from({ length: 12 }, (_, i) => 22 + i)
    );
    expect(getYear(trend(2024, 3), 2027)).toEqual([34, 35]);
  });

  it('has nothing for a year that is not complete or not known', () => {
    expect(getYear(trend(2024, 3), 2024)).toEqual([]);
    expect(getYear(trend(2024, 3), 2028)).toEqual([]);
    expect(getYear(trend(2024, 1), 2024)).toHaveLength(12);
  });
});

describe('getToolView', () => {
  const show = (result: Partial<AssistantToolResult>): ToolView =>
    getToolView(
      { hasEmployee: true, ...result } as AssistantToolResult,
      (key, values) => (values ? `${key} ${JSON.stringify(values)}` : key),
      TestBed.inject(LocaleService)
    );

  it('calculates the figures of the year', () => {
    const view = show({
      tool: 'get_statistics',
      year: 2025,
      statistics: trend(2024, 1),
    });
    expect(view.figures.map(f => f.value)).toEqual(['124', '12', '0', '0%']);
  });

  it('shows the largest groups first and the others at the end', () => {
    const group = (name: string, rank: number | null, people: number) => ({
      name,
      rank,
      headcount: Array(37).fill(people),
      hires: Array(36).fill(0),
      leavers: Array(36).fill(0),
    });
    const by = (groupBy: 'City' | 'Department') =>
      show({
        tool: 'get_statistics',
        year: 2025,
        groupBy,
        statistics: {
          ...trend(2024, 1),
          groups: [
            group('', null, 9),
            group('Turin', 1, 3),
            group('', 2, 1),
            group('Milan', 0, 5),
            group('Rome', 3, 0),
          ],
        } as unknown as WorkforceTrend,
      });

    expect(by('City').rows.map(r => r.title)).toEqual([
      'Milan',
      'Turin',
      'employees.reports.notSpecified',
      'statistics.others',
    ]);
    expect(by('City').figures[0].value).toBe('18');
    // The past of a city is not known
    expect(by('City').rows[0].notes).toHaveLength(1);
    expect(by('Department').rows[0].notes).toHaveLength(4);
  });

  it('says that something is private, without any figure or link', () => {
    const view = show({ tool: 'get_statistics', year: 2025, isPrivate: true });
    expect(view.intro).toBe('assistant.view.private');
    expect([view.figures, view.rows, view.link]).toEqual([[], [], undefined]);
  });

  it('says which departments there are when the name is not clear', () => {
    const view = show({
      tool: 'get_statistics',
      department: 'Kitchen',
      departmentNames: ['Sales'],
    });
    expect(view.title).toContain('Kitchen');
    expect(view.rows).toEqual([{ title: 'Sales', notes: [] }]);
    expect(view.figures).toEqual([]);
  });

  it('marks what costs more than its budget, but not without a budget', () => {
    const row = { kind: 'Department' as const, costSoFar: 1 };
    const rows = [
      { ...row, name: 'All', budget: 100, expectedCost: 150 },
      { ...row, name: 'Sales', budget: 50, expectedCost: 60 },
      { ...row, name: 'IT', budget: 50, expectedCost: 50 },
    ];
    const budget = { currency: 'EUR', contributionPercent: 30, rows };

    const view = show({
      tool: 'get_department_budget',
      budget: { ...budget, exists: true },
    });
    expect(view.figures.at(-1)).toMatchObject({ bad: true });
    expect(view.rows.map(r => !!r.bad)).toEqual([true, false]);

    const without = show({
      tool: 'get_department_budget',
      budget: { ...budget, exists: false },
    });
    expect(without.rows.some(r => r.bad)).toBe(false);
    expect(without.notes).toContain('budgets.none');
  });

  it('does not say why somebody of the team is away', () => {
    const view = show({
      tool: 'get_team_leave',
      status: 'Approved',
      total: 1,
      teamLeave: [
        {
          employeeName: 'Anna',
          type: 'Sick',
          startDate: '2027-03-01',
          endDate: '2027-03-01',
          dayPart: null,
        } as never,
      ],
    });
    expect(JSON.stringify(view)).toContain('Anna');
    expect(JSON.stringify(view)).not.toContain('Sick');
  });
});
