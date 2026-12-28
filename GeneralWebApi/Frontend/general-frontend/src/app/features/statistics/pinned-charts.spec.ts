import { loadCharts, saveCharts } from './pinned-charts';
import { ChartSpec } from './workforce-metrics';

describe('pinned charts', () => {
  beforeEach(() => localStorage.clear());

  it('start with some charts, and only with those the user may see', () => {
    expect(loadCharts('1', true).map(c => c.metric)).toContain('leaveDays');
    const metrics = loadCharts('1', false).map(chart => chart.metric);
    expect(metrics).toContain('headcount');
    expect(metrics).not.toContain('leaveDays');
  });

  it('are kept for each user, also when all are removed', () => {
    const chart: ChartSpec = { metric: 'hires', split: 'None', type: 'line' };
    saveCharts('1', [chart]);
    saveCharts('2', []);
    expect(loadCharts('1', true)).toEqual([chart]);
    expect(loadCharts('2', true)).toEqual([]);
  });

  it('leave out what is not known or not allowed anymore', () => {
    localStorage.setItem(
      'statistics_board_1',
      JSON.stringify([
        { metric: 'happiness', split: 'None', type: 'line' },
        { metric: 'hires', split: 'None', type: 'pie' },
        null,
        { metric: 'headcount', split: 'City', type: 'rank' },
        { metric: 'hires', split: 'Department', type: 'line' },
      ])
    );
    expect(loadCharts('1', false)).toEqual([
      { metric: 'hires', split: 'Department', type: 'line' },
    ]);
  });

  it('survive something unreadable', () => {
    localStorage.setItem('statistics_board_1', '{');
    expect(loadCharts('1', true).length).toBeGreaterThan(0);
  });
});
