import { describe, expect, it } from 'vitest';
import { defaultTableState, hasFilters, parseTableState, toSearchParams, totalPages, type TableState } from '../tableState';

const parse = (query: string) => parseTableState(new URLSearchParams(query));

describe('parseTableState', () => {
  it('returns the defaults for an empty URL', () => {
    expect(parse('')).toEqual(defaultTableState());
  });

  it('reads every parameter', () => {
    expect(parse('search=grid&region=York&region=Leeds&health=Poor&sort=health&dir=desc&page=3&pageSize=50')).toEqual({
      search: 'grid',
      regions: ['York', 'Leeds'],
      health: ['Poor'],
      sort: 'health',
      dir: 'desc',
      page: 3,
      pageSize: 50,
    } satisfies TableState);
  });

  it('falls back to the defaults for invalid values', () => {
    const state = parse('sort=voltage&dir=sideways&page=-2&pageSize=1000&health=Broken');

    expect(state).toEqual(defaultTableState());
  });

  it.each(['page=0', 'page=1.5', 'page=abc', 'pageSize=7'])('ignores %s', (query) => {
    expect(parse(query)).toEqual(defaultTableState());
  });

  it('drops empty and repeated regions', () => {
    expect(parse('region=York&region=&region=%20&region=York').regions).toEqual(['York']);
  });

  it('puts health values in severity order without repeats', () => {
    expect(parse('health=Critical&health=Good&health=Critical').health).toEqual(['Good', 'Critical']);
  });

  it('trims the search and cuts it to the API limit', () => {
    expect(parse('search=%20%20grid%20').search).toBe('grid');
    expect(parse(`search=${'x'.repeat(150)}`).search).toHaveLength(100);
  });
});

describe('toSearchParams', () => {
  it('leaves out default values, so the default view has a clean URL', () => {
    expect(toSearchParams(defaultTableState()).toString()).toBe('');
  });

  it('round-trips through parseTableState', () => {
    const state: TableState = {
      search: 'Grid T1',
      regions: ['York', 'Leeds'],
      health: ['Fair', 'Critical'],
      sort: 'region',
      dir: 'desc',
      page: 4,
      pageSize: 10,
    };

    expect(parseTableState(toSearchParams(state))).toEqual(state);
  });

  it('encodes special characters in the search', () => {
    const params = toSearchParams({ ...defaultTableState(), search: '50% & more' });

    expect(params.toString()).toBe('search=50%25+%26+more');
    expect(parseTableState(params).search).toBe('50% & more');
  });
});

describe('helpers', () => {
  it('hasFilters ignores whitespace-only search', () => {
    expect(hasFilters({ ...defaultTableState(), search: '  ' })).toBe(false);
    expect(hasFilters({ ...defaultTableState(), health: ['Poor'] })).toBe(true);
  });

  it('totalPages is at least 1', () => {
    expect(totalPages(0, 25)).toBe(1);
    expect(totalPages(25, 25)).toBe(1);
    expect(totalPages(26, 25)).toBe(2);
  });
});
