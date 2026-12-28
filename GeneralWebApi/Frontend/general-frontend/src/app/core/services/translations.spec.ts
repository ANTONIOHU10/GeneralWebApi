import { readFileSync, readdirSync } from 'node:fs';
import { join } from 'node:path';
import en from '../../../assets/i18n/en.json';
import es from '../../../assets/i18n/es.json';
import italian from '../../../assets/i18n/it.json';
import zh from '../../../assets/i18n/zh.json';

type Texts = Record<string, string>;

/** "leave.title" -> "My leave" */
function flatten(value: object, prefix = ''): Texts {
  return Object.entries(value).reduce<Texts>(
    (texts, [key, child]) =>
      typeof child === 'object' && child !== null
        ? { ...texts, ...flatten(child, `${prefix}${key}.`) }
        : { ...texts, [prefix + key]: String(child) },
    {}
  );
}

const getValues = (text: string) =>
  [...new Set(text.match(/\{\{\s*\w+\s*\}\}/g) ?? [])]
    .map(value => value.replace(/\s/g, ''))
    .sort();

const english = flatten(en);

describe.each([
  ['Spanish', es],
  ['Italian', italian],
  ['Chinese', zh],
])('%s texts', (_language, file) => {
  const texts = flatten(file);

  it('have the same keys as the English ones', () => {
    expect({
      missing: Object.keys(english).filter(key => !(key in texts)),
      unknown: Object.keys(texts).filter(key => !(key in english)),
    }).toEqual({ missing: [], unknown: [] });
  });

  it('are not empty and use the same values', () => {
    const wrong = Object.keys(texts).filter(
      key =>
        key in english &&
        (!texts[key].trim() !== !english[key].trim() ||
          getValues(texts[key]).join() !== getValues(english[key]).join())
    );
    expect(wrong).toEqual([]);
  });
});

describe('texts used in the code', () => {
  it('exist', () => {
    const code = readdirSync('src/app', { recursive: true, encoding: 'utf8' })
      .filter(file => /(?<!\.spec)\.(ts|html)$/.test(file))
      .map(file => readFileSync(join('src/app', file), 'utf8'))
      .join('\n');
    // t('a.b'), translate('a.b') and 'a.b' | translate. Keys put together
    // from parts are not found
    const keys = [
      /\b(?:t|translate)\(\s*'([\w-]+(?:\.[\w-]+)+)'/g,
      /'([\w-]+(?:\.[\w-]+)+)'\s*\|\s*translate/g,
    ].flatMap(pattern => [...code.matchAll(pattern)].map(match => match[1]));

    expect(keys.length).toBeGreaterThan(500);
    expect([...new Set(keys)].filter(key => !(key in english))).toEqual([]);
  });
});
