import { readPolicyFile } from './policy-file';

describe('readPolicyFile', () => {
  it('reads the header, also with the lines of Windows', () => {
    const file =
      '---\r\ntitle: Office: Milan\r\naccess: manager\r\nvalidUntil: 2026-12-31\r\n---\r\n## Desks\r\nFree\r\n';

    expect(readPolicyFile('a.md', file)).toEqual({
      title: 'Office: Milan',
      access: 'manager',
      validUntil: '2026-12-31',
      text: '## Desks\r\nFree',
    });
  });

  it('leaves the access open when the file does not say it', () => {
    for (const file of [
      '\uFEFFOnly text',
      '---\naccess: everybody\nvalidUntil: soon\n---\nOnly text',
    ])
      expect(readPolicyFile('Travel rules.v2.txt', file)).toEqual({
        title: 'Travel rules.v2',
        validUntil: null,
        text: 'Only text',
      });
  });
});
