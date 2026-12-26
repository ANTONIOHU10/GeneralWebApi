// Path: GeneralWebApi/Frontend/general-frontend/src/app/features/employees/employee-hierarchy/chart-layout.ts
import { EmployeeHierarchy } from 'app/contracts/employees/employee.model';

/** The rows that can be too long to show at once */
export type TeamRow = 'team' | 'reports';

/** Column and row of a card. Columns can be halves, to center a row. */
interface Place {
  key: string;
  x: number;
  row: number;
}

export type ChartNode = Place &
  (
    | { type: 'person'; person: EmployeeHierarchy; current: boolean }
    | { type: 'more'; teamRow: TeamRow; hidden: number }
    | { type: 'noManager' | 'noReports' }
  );

/** The people below one card, from the first column to the last */
export interface ChartLink {
  x: number;
  row: number;
  from: number;
  to: number;
  children: number[];
}

export interface Chart {
  nodes: ChartNode[];
  links: ChartLink[];
  columns: number;
  rows: number;
}

/** Cards of a row at first, with the one to show more */
const ROW_SIZE = 4;

/** Center of a row. More people are added at its end, so nothing else moves. */
const centerOf = (count: number) => (Math.min(count, ROW_SIZE) - 1) / 2;

/** Place the people around an employee, from the upper manager to the reports */
export function buildChart(
  person: EmployeeHierarchy,
  extra: Record<TeamRow, number>
): Chart {
  const nodes: ChartNode[] = [];
  const links: ChartLink[] = [];
  const { manager } = person;
  let row = 0;

  const addPerson = (item: EmployeeHierarchy, x: number) =>
    nodes.push({
      type: 'person',
      key: `${row}-${item.id}`,
      x,
      row,
      person: item,
      current: item.id === person.id && item.id !== manager?.manager?.id,
    });
  const addRow = (people: EmployeeHierarchy[], teamRow: TeamRow, x: number) => {
    const all = people.length <= ROW_SIZE;
    const shown = all ? people : people.slice(0, ROW_SIZE - 1 + extra[teamRow]);
    const hidden = people.length - shown.length;
    const start = x - centerOf(people.length);
    shown.forEach((item, i) => addPerson(item, start + i));
    if (hidden) {
      nodes.push({
        type: 'more',
        key: teamRow,
        x: start + shown.length,
        row,
        teamRow,
        hidden,
      });
    }
    const count = shown.length + (hidden ? 1 : 0);
    const children = Array.from({ length: count }, (_, i) => start + i);
    links.push({
      x,
      row,
      from: Math.min(x, start),
      to: Math.max(x, start + count - 1),
      children,
    });
    return shown.findIndex(({ id }) => id === person.id) + start;
  };
  const link = () => links.push({ x: 0, row, from: 0, to: 0, children: [0] });

  let personX = 0;
  if (manager) {
    if (manager.manager) {
      addPerson(manager.manager, 0);
      row++;
      link();
    }
    addPerson(manager, 0);
    row++;
    personX = addRow(startNear(manager.subordinates, person.id), 'team', 0);
  } else {
    nodes.push({ type: 'noManager', key: 'noManager', x: 0, row });
    row++;
    link();
    addPerson(person, 0);
  }

  row++;
  if (person.subordinates.length) {
    addRow(person.subordinates, 'reports', personX);
  } else {
    nodes.push({ type: 'noReports', key: 'noReports', x: personX, row });
    links.push({
      x: personX,
      row,
      from: personX,
      to: personX,
      children: [personX],
    });
  }

  // The first column is 0
  const columns = nodes.map(({ x }) => x);
  const left = Math.min(...columns);
  return {
    nodes: nodes.map(node => ({ ...node, x: node.x - left })),
    links: links.map(({ x, row, from, to, children }) => ({
      x: x - left,
      row,
      from: from - left,
      to: to - left,
      children: children.map(child => child - left),
    })),
    columns: Math.max(...columns) - left + 1,
    rows: row + 1,
  };
}

/** Start with the person before the employee, to show the employee at first */
function startNear(
  people: EmployeeHierarchy[],
  id: number
): EmployeeHierarchy[] {
  if (people.length <= ROW_SIZE) return people;
  const index = people.findIndex(person => person.id === id);
  const start = Math.max(0, index - 1);
  return [...people.slice(start), ...people.slice(0, start)];
}
