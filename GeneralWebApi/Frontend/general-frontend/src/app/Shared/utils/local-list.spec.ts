import { LocalList } from './local-list';

interface Row {
  name: string;
  size: number | null;
}

function createList(count = 0): LocalList<Row> {
  const list = new LocalList<Row>(row => row.name);
  list.all.set(
    Array.from({ length: count }, (_, i) => ({ name: `Row ${i}`, size: i }))
  );
  return list;
}

describe('LocalList', () => {
  it('finds text without regard to case and spaces around it', () => {
    const list = createList();
    list.all.set([
      { name: 'Anna Rossi', size: 1 },
      { name: 'Ugo Bianchi', size: 2 },
    ]);
    list.search('  ROSSI ');
    expect(list.page().map(row => row.name)).toEqual(['Anna Rossi']);
  });

  it('sorts numbers by value and does not change the loaded list', () => {
    const list = createList();
    const rows = [10, 9, null, 100].map(size => ({ name: `${size}`, size }));
    list.all.set(rows);
    list.sort({ column: 'size', direction: 'desc' });
    expect(list.page().map(row => row.size)).toEqual([100, 10, 9, null]);
    expect(rows.map(row => row.size)).toEqual([10, 9, null, 100]);
  });

  it('goes back to a page that exists when rows disappear', () => {
    const list = createList(21);
    list.goToPage(3);
    expect(list.page()).toHaveLength(1);

    list.all.update(rows => rows.slice(0, 20));
    expect(list.currentPage()).toBe(2);
    expect(list.page()).toHaveLength(10);
  });

  it('starts at the first page after a search', () => {
    const list = createList(30);
    list.goToPage(3);
    list.search('row');
    expect(list.currentPage()).toBe(1);
  });

  it('has one empty page without rows', () => {
    const list = createList();
    expect([list.totalPages(), list.currentPage()]).toEqual([1, 1]);
    expect(list.page()).toEqual([]);
  });
});
