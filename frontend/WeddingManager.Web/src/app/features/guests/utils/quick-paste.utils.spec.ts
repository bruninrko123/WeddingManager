import { AgeGroup, GuestCustomField, GuestGroupResponse } from '../models/guest-attendance.models';
import {
  buildDraftsFromSpreadsheetRows,
  flagDuplicateDrafts,
  parseQuickPaste,
} from './quick-paste.utils';

function makeExistingGroup(overrides: Partial<GuestGroupResponse>): GuestGroupResponse {
  return {
    id: 'g1',
    weddingId: 'w1',
    name: 'Família Oliveira',
    phone: '+55 (11) 99999-1111',
    confirmCode: 'code-1',
    customValues: {},
    createdAt: '2026-12-01T10:00:00Z',
    guests: [],
    ...overrides,
  };
}

describe('quick-paste.utils', () => {
  it('parses household colon lines, multilingual age tags, +1 suffixes, and plain lines', () => {
    const input = [
      'Família Oliveira: Carlos, Maria, Pedro (criança), Lia (bebê)',
      'Lucas Silva +1',
      'Sofia Mendes (+1)',
      'Tom (child)',
      'Maya (infant)',
      'Nina (niño)',
      'Rafael Costa',
    ].join('\n');

    const drafts = parseQuickPaste(input);
    expect(drafts.length).toBe(7);

    // Household with 4 members including child & infant
    expect(drafts[0].name).toBe('Família Oliveira');
    expect(drafts[0].guests.map((g) => [g.fullName, g.ageGroup, g.isPlusOne])).toEqual([
      ['Carlos', AgeGroup.Adult, false],
      ['Maria', AgeGroup.Adult, false],
      ['Pedro', AgeGroup.Child, false],
      ['Lia', AgeGroup.Infant, false],
    ]);

    // +1 suffix
    expect(drafts[1].name).toBe('Lucas Silva');
    expect(drafts[1].guests.length).toBe(2);
    expect(drafts[1].guests[0].fullName).toBe('Lucas Silva');
    expect(drafts[1].guests[1].isPlusOne).toBe(true);
    expect(drafts[1].guests[1].fullName).toBe('');

    // (+1) suffix
    expect(drafts[2].name).toBe('Sofia Mendes');
    expect(drafts[2].guests.length).toBe(2);
    expect(drafts[2].guests[1].isPlusOne).toBe(true);

    // Multilingual age hints
    expect(drafts[3].guests[0].ageGroup).toBe(AgeGroup.Child);
    expect(drafts[4].guests[0].ageGroup).toBe(AgeGroup.Infant);
    expect(drafts[5].guests[0].ageGroup).toBe(AgeGroup.Child);

    // Plain name
    expect(drafts[6].name).toBe('Rafael Costa');
    expect(drafts[6].guests.length).toBe(1);
    expect(drafts[6].guests[0].ageGroup).toBe(AgeGroup.Adult);
  });

  it('parses tab-separated rows pasted from Excel/Google Sheets with headers', () => {
    const customFields: GuestCustomField[] = [
      { id: 'cf1', key: 'mesa', label: 'Mesa', displayOrder: 0 },
    ];
    const tsv = [
      'Grupo\tNome\tIdade\tMesa',
      'Silva\tJoão Silva\tAdulto\tMesa 4',
      'Silva\tBia Silva\tCriança\tMesa 4',
    ].join('\n');

    const drafts = parseQuickPaste(tsv, customFields);
    expect(drafts.length).toBe(1);
    expect(drafts[0].name).toBe('Silva');
    expect(drafts[0].customValues['mesa']).toBe('Mesa 4');
    expect(drafts[0].guests.map((g) => g.ageGroup)).toEqual([AgeGroup.Adult, AgeGroup.Child]);
  });

  it('regroups spreadsheet rows client-side when column mapping changes and flags duplicates', () => {
    const rawRows = [
      { ColA: 'Familia Oliveira', ColB: 'Carlos', ColC: '5511999991111', ColD: 'Adult' },
      { ColA: 'Familia Oliveira', ColB: 'Pedro', ColC: '5511999991111', ColD: 'Child' },
      { ColA: 'New Friends', ColB: 'Elena', ColC: '5511888882222', ColD: 'Adult' },
    ];

    const grouped = buildDraftsFromSpreadsheetRows(rawRows, {
      group: 'ColA',
      guest_name: 'ColB',
      phone: 'ColC',
      age_group: 'ColD',
    });
    expect(grouped.length).toBe(2);
    expect(grouped[0].guests.length).toBe(2);
    expect(grouped[0].guests[1].ageGroup).toBe(AgeGroup.Child);

    const flagged = flagDuplicateDrafts(grouped, [makeExistingGroup({})]);
    expect(flagged[0].isDuplicate).toBe(true);
    expect(flagged[0].duplicateReason).toBe('both');
    expect(flagged[1].isDuplicate).toBe(false);

    // Remapping group column to guest name produces 3 solo groups without re-upload
    const remapped = buildDraftsFromSpreadsheetRows(rawRows, {
      group: 'ColB',
      guest_name: 'ColB',
      phone: 'ColC',
      age_group: 'ColD',
    });
    expect(remapped.length).toBe(3);
  });
});
