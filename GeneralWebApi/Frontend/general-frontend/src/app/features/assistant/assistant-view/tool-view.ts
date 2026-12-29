// Path: GeneralWebApi/Frontend/general-frontend/src/app/features/assistant/assistant-view/tool-view.ts
import { LocaleService } from '@core/services/locale.service';
import { AssistantToolResult } from 'app/contracts/assistant/assistant.model';
import {
  WorkforceTrend,
  WorkforceTrendGroup,
} from 'app/contracts/employees/workforce-trend.model';
import { Translator } from '../../../Shared/utils/translator';
import { getBenefitName } from '../../employees/employee-benefits/benefit-values';
import { getEmploymentTypeLabelKey } from '../../employees/employee-status';
import { formatPeriod } from '../../leave/leave-period';
import { combine, measure } from '../../statistics/workforce-metrics';

export interface ToolFigure {
  label: string;
  value: string;
  bad?: boolean;
}

export interface ToolRow {
  title: string;
  notes: string[];
  /** What is wrong with it */
  bad?: string;
  link?: string;
}

/** What a tool found, ready to be shown: they differ only in this */
export interface ToolView {
  /** Whose data it is */
  intro: string;
  title?: string;
  figures: ToolFigure[];
  rows: ToolRow[];
  /** How many there are, when the rows are not all */
  total?: number;
  notes: string[];
  link?: string;
}

/** The months of a year in the data, empty when they do not begin with January */
export function getYear(trend: WorkforceTrend, year: number): number[] {
  const january = (year - trend.firstYear) * 12 - (trend.firstMonth - 1);
  const known = trend.groups[0]?.hires.length ?? 0;
  return january < 0
    ? []
    : Array.from({ length: 12 }, (_, i) => january + i).filter(
        month => month < known
      );
}

export function getToolView(
  result: AssistantToolResult,
  t: Translator,
  locale: LocaleService
): ToolView {
  const view: ToolView = {
    intro: t('assistant.view.company'),
    figures: [],
    rows: [],
    notes: [],
    link: LINKS[result.tool],
  };
  const money = (value: number, currency?: string | null) =>
    locale.formatNumber(value, {
      style: 'currency',
      currency: /^[A-Z]{3}$/.test(currency ?? '') ? currency! : 'EUR',
      maximumFractionDigits: 0,
    });
  const day = (value: string) =>
    locale.formatDay(`${value.slice(0, 10)}T00:00:00`);
  const list = <T>(items: T[], toRow: (item: T) => ToolRow) => {
    view.rows = items.map(toRow);
    if ((result.total ?? 0) > items.length) view.total = result.total;
    if (!items.length) view.notes.push(t('assistant.view.empty'));
  };

  if (result.departmentNames) {
    view.title = t('assistant.view.whichDepartment', {
      name: result.department ?? '',
    });
    view.rows = result.departmentNames.map(title => ({ title, notes: [] }));
    return view;
  }

  if (result.isPrivate) {
    return { ...view, intro: t('assistant.view.private'), link: undefined };
  }

  switch (result.tool) {
    case 'get_statistics': {
      view.title = `${result.department ?? t('assistant.view.wholeCompany')} · ${result.year}`;
      const { groupBy } = result;
      if (groupBy) view.title += ` · ${t('statistics.splits.' + groupBy)}`;
      const trend = result.statistics;
      const months = trend && result.year ? getYear(trend, result.year) : [];
      if (!trend || !months.length) {
        view.notes.push(t('assistant.view.noYear'));
        break;
      }
      const all = combine(trend.groups);
      const number = (value: number | null, percent = false) =>
        value === null
          ? '–'
          : locale.formatNumber(
              value,
              percent ? { style: 'percent', maximumFractionDigits: 1 } : {}
            );
      const getFigures = (values: typeof all): ToolFigure[] =>
        (['headcount', 'hires', 'leavers', 'turnover'] as const).map(
          metric => ({
            label: t('statistics.metrics.' + metric),
            value: number(
              measure(values, metric, months),
              metric === 'turnover'
            ),
          })
        );
      view.figures = getFigures(all);
      if (groupBy) {
        const people = (group: WorkforceTrendGroup) =>
          measure(combine([group]), 'headcount', months) ?? 0;
        view.rows = trend.groups
          .filter(group => people(group) > 0)
          // The others together come last, also when they are many
          .sort(
            (a, b) =>
              Number(a.rank === null) - Number(b.rank === null) ||
              people(b) - people(a)
          )
          .map(group => ({
            title:
              group.rank === null
                ? t('statistics.others')
                : !group.name
                  ? t('employees.reports.notSpecified')
                  : groupBy === 'EmploymentType'
                    ? t(getEmploymentTypeLabelKey(group.name))
                    : group.name,
            notes: getFigures(combine([group]))
              // The past of a city is not known, only who lives there now
              .slice(0, groupBy === 'City' ? 1 : undefined)
              .map(figure => `${figure.label} ${figure.value}`),
          }));
      }
      if (months.length < 12 || result.year === new Date().getFullYear()) {
        view.notes.push(t('assistant.view.untilToday'));
      }
      break;
    }

    case 'find_employees':
      view.intro = t('assistant.view.directory');
      list(result.people ?? [], person => ({
        title: person.name,
        link: `/private/employees/${person.id}`,
        notes: [
          person.position,
          person.department,
          person.manager &&
            `${t('employees.detail.fields.manager')}: ${person.manager}`,
          person.email,
          person.startsOn &&
            t('assistant.view.startsOn', { date: day(person.startsOn) }),
        ].filter(note => !!note) as string[],
      }));
      break;

    case 'get_missing_data': {
      const { counts, rows } = result.missingData!;
      view.intro = t('assistant.view.missingIntro');
      view.title = result.department ?? undefined;
      view.figures = counts.map(({ name, count }) => ({
        label: t('assistant.view.missing.' + name),
        value: locale.formatNumber(count),
      }));
      list(rows, row => ({
        title: row.name,
        link: `/private/employees/${row.id}`,
        notes: row.department ? [row.department] : [],
        bad: row.missing
          .map(name => t('assistant.view.missing.' + name))
          .join(', '),
      }));
      break;
    }

    case 'get_department_budget': {
      const budget = result.budget!;
      const { currency, exists } = budget;
      view.title = `${result.department ?? t('assistant.view.wholeCompany')} · ${result.year}`;
      const [first, ...others] = budget.rows;
      const left = first.budget - first.expectedCost;
      view.figures = [
        ...(exists
          ? [
              {
                label: t('budgets.title'),
                value: money(first.budget, currency),
              },
            ]
          : []),
        {
          label: t('budgets.tiles.soFar'),
          value: money(first.costSoFar, currency),
        },
        {
          label: t('budgets.tiles.expected'),
          value: money(first.expectedCost, currency),
        },
        ...(exists
          ? [
              {
                label: t('budgets.tiles.left'),
                value: money(left, currency),
                bad: left < 0,
              },
            ]
          : []),
      ];
      // Without a budget the costs of each department would all be "too much"
      list(others, row => ({
        title:
          row.kind === 'NoDepartment' ? t('budgets.noDepartment') : row.name,
        notes: [
          exists
            ? t('assistant.view.costOf', {
                cost: money(row.expectedCost, currency),
                budget: money(row.budget, currency),
              })
            : money(row.expectedCost, currency),
        ],
        bad:
          exists && row.expectedCost > row.budget
            ? t('assistant.view.over', {
                amount: money(row.expectedCost - row.budget, currency),
              })
            : undefined,
      }));
      view.notes = [];
      if (!exists) view.notes.push(t('budgets.none'));
      if (!budget.contributionPercent) {
        view.notes.push(t('budgets.noContributions'));
      }
      break;
    }

    case 'get_projects':
      if (result.status === 'OverBudget') {
        view.title = t('assistant.view.overBudget');
      }
      list(result.projects ?? [], project => ({
        title: project.name,
        notes: [
          t('assistant.view.soFar', {
            cost: money(project.costSoFar, project.currency),
          }),
          t('assistant.view.costOf', {
            cost: money(project.expectedCost, project.currency),
            budget: money(project.budget, project.currency),
          }),
        ],
        bad:
          project.expectedCost > project.budget
            ? t('assistant.view.over', {
                amount: money(
                  project.expectedCost - project.budget,
                  project.currency
                ),
              })
            : undefined,
      }));
      break;

    case 'get_my_benefits':
      view.intro = t('assistant.data.own');
      list(result.benefits ?? [], benefit => {
        const amount = `${locale.formatNumber(benefit.amount, { maximumFractionDigits: 2 })} ${benefit.currency}`;
        return {
          title: getBenefitName(t, benefit.typeKey, benefit.typeName),
          notes: [
            benefit.kind === 'Units'
              ? `${benefit.quantity} × ${amount}`
              : benefit.kind === 'Monthly'
                ? `${amount} ${t('benefits.perMonth')}`
                : amount,
            benefit.endDate
              ? `${day(benefit.startDate)} – ${day(benefit.endDate)}`
              : benefit.kind === 'Monthly'
                ? t('assistant.view.since', { date: day(benefit.startDate) })
                : day(benefit.startDate),
          ],
        };
      });
      view.notes.push(t('benefits.gross'));
      break;

    case 'get_my_tasks':
      view.intro = t('assistant.data.own');
      list(result.tasks ?? [], task => ({
        title: task.title,
        notes: [task.dueDate ? day(task.dueDate) : t('tasks.due.none')],
        bad: task.isOverdue ? t('assistant.view.overdue') : undefined,
      }));
      break;

    case 'get_team_leave':
      view.intro = t('assistant.view.team');
      view.title = [
        t('leave.statuses.' + result.status),
        result.from && result.to && getDays(result.from, result.to, locale, t),
      ]
        .filter(Boolean)
        .join(' · ');
      list(result.teamLeave ?? [], row => ({
        title: row.employeeName,
        // No type: that somebody is ill does not belong in an overview
        notes: [formatPeriod(row, locale, t)],
      }));
      break;

    case 'get_open_checklists':
      view.intro = t('assistant.view.checklists');
      list(result.checklists ?? [], checklist => {
        const open = checklist.items
          .filter(item => !item.completedAt)
          .sort((a, b) => a.dueDate.localeCompare(b.dueDate));
        return {
          title: `${checklist.employeeName} · ${t('onboarding.kinds.' + checklist.kind)}`,
          notes: open
            .slice(0, 3)
            .map(
              item =>
                `${item.key ? t('onboarding.items.' + item.key) : (item.title ?? '')} (${day(item.dueDate)})`
            )
            .concat(
              open.length > 3
                ? t('assistant.view.moreItems', { count: open.length - 3 })
                : []
            ),
        };
      });
      break;
  }
  return view;
}

/** The days that a list is limited to */
export const getDays = (
  startDate: string,
  endDate: string,
  locale: LocaleService,
  t: Translator
): string => formatPeriod({ startDate, endDate, dayPart: null }, locale, t);

const LINKS: Record<string, string> = {
  get_statistics: '/private/statistics',
  find_employees: '/private/employees',
  get_missing_data: '/private/employees',
  get_department_budget: '/private/budgets',
  get_projects: '/private/projects',
  get_my_tasks: '/private/tasks',
  get_team_leave: '/private/leave-search',
  get_open_checklists: '/private/onboarding',
};
