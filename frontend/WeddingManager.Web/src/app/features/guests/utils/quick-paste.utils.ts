import {
  AgeGroup,
  GuestCustomField,
  GuestGroupResponse,
  ImportGuestGroupInput,
} from '../models/guest-attendance.models';

export interface ImportGuestDraft {
  localId: string;
  fullName: string;
  ageGroup: AgeGroup;
  isPlusOne: boolean;
  dietaryNotes: string;
}

export interface ImportGroupDraft {
  localId: string;
  name: string;
  contactName: string;
  phone: string;
  email: string;
  side: string;
  customValues: Record<string, string>;
  guests: ImportGuestDraft[];
  isDuplicate: boolean;
  duplicateReason?: 'name' | 'phone' | 'both';
}

let draftSeq = 1;
function nextLocalId(prefix: string): string {
  return `${prefix}-${draftSeq++}`;
}

export function normalizeMatchText(value?: string | null): string {
  if (!value) return '';
  return value
    .normalize('NFD')
    .replace(/[\u0300-\u036f]/g, '')
    .toLowerCase()
    .replace(/\s+/g, ' ')
    .trim();
}

export function normalizePhoneDigits(value?: string | null): string {
  if (!value) return '';
  return value.replace(/\D/g, '');
}

function normalizeHeaderToken(value: string): string {
  return normalizeMatchText(value)
    .replace(/[^a-z0-9]+/g, ' ')
    .trim();
}

const CHILD_TOKENS = new Set([
  'child',
  'kid',
  'crianca',
  'nino',
  'nina',
  'menor',
  'children',
  'kids',
]);

const INFANT_TOKENS = new Set([
  'infant',
  'baby',
  'bebe',
  'toddler',
  'recem nascido',
  'bebe de colo',
]);

export function parseAgeGroupValue(raw?: string | null): AgeGroup {
  const norm = normalizeHeaderToken(raw ?? '');
  if (!norm) return AgeGroup.Adult;
  if (INFANT_TOKENS.has(norm) || norm.includes('infant') || norm.includes('bebe') || norm.includes('baby')) {
    return AgeGroup.Infant;
  }
  if (CHILD_TOKENS.has(norm) || norm.includes('child') || norm.includes('crianca') || norm.includes('nino') || norm.includes('nina') || norm.includes('kid')) {
    return AgeGroup.Child;
  }
  return AgeGroup.Adult;
}

const YES_TOKENS = new Set([
  'yes',
  'y',
  'true',
  '1',
  'sim',
  's',
  'si',
  'x',
  '+1',
  'plus one',
  'acompanhante',
  'acompanante',
]);

export function parseBooleanPlusOne(raw?: string | null): boolean {
  const norm = normalizeMatchText(raw ?? '');
  if (!norm) return false;
  return YES_TOKENS.has(norm);
}

const PARENTHETICAL_AGE_REGEX = /\(([^)]+)\)\s*$/;
const PLUS_ONE_SUFFIX_REGEX = /\s*(?:\(\s*\+\s*1\s*\)|\+\s*1)\s*$/i;

function parsePersonToken(rawToken: string): ImportGuestDraft[] {
  let text = rawToken.trim().replace(/^[-*•\d.)\s]+/, (prefix) => {
    // Only strip leading bullet/numbering markers when separated by space or bullet
    if (/^[-*•]\s+/.test(prefix) || /^\d+[.)]\s+/.test(prefix)) return '';
    return prefix;
  }).trim();

  if (!text) return [];

  let hasPlusOne = false;
  if (PLUS_ONE_SUFFIX_REGEX.test(text)) {
    hasPlusOne = true;
    text = text.replace(PLUS_ONE_SUFFIX_REGEX, '').trim();
  }

  let ageGroup = AgeGroup.Adult;
  const parenMatch = PARENTHETICAL_AGE_REGEX.exec(text);
  if (parenMatch) {
    const inside = normalizeHeaderToken(parenMatch[1]);
    if (CHILD_TOKENS.has(inside) || INFANT_TOKENS.has(inside)) {
      ageGroup = parseAgeGroupValue(inside);
      text = text.slice(0, parenMatch.index).trim();
    } else if (inside === '1' || inside === 'plus 1' || inside === 'plus one' || inside === 'acompanhante' || inside === 'acompanante') {
      hasPlusOne = true;
      text = text.slice(0, parenMatch.index).trim();
    }
  }

  // Handle another trailing +1 if age tag appeared after +1
  if (PLUS_ONE_SUFFIX_REGEX.test(text)) {
    hasPlusOne = true;
    text = text.replace(PLUS_ONE_SUFFIX_REGEX, '').trim();
  }

  const results: ImportGuestDraft[] = [];
  if (text.length > 0) {
    results.push({
      localId: nextLocalId('guest'),
      fullName: text,
      ageGroup,
      isPlusOne: false,
      dietaryNotes: '',
    });
  }

  if (hasPlusOne) {
    results.push({
      localId: nextLocalId('guest'),
      fullName: '',
      ageGroup: AgeGroup.Adult,
      isPlusOne: true,
      dietaryNotes: '',
    });
  }

  return results;
}

const TSV_HEADER_KEYWORDS = new Set([
  'group', 'grupo', 'family', 'familia', 'household',
  'guest', 'guest name', 'name', 'nome', 'nome do convidado', 'nombre', 'invitado',
  'phone', 'whatsapp', 'telefone', 'telefono', 'email', 'side', 'lado', 'age', 'age group', 'faixa etaria',
]);

function parseTsvPaste(lines: string[], customFields: GuestCustomField[]): ImportGroupDraft[] {
  const splitRows = lines.map((line) => line.split('\t').map((cell) => cell.trim()));
  if (splitRows.length === 0) return [];

  const firstRowNorm = splitRows[0].map((c) => normalizeHeaderToken(c));
  const looksLikeHeader = firstRowNorm.some((c) => TSV_HEADER_KEYWORDS.has(c));

  if (looksLikeHeader && splitRows.length > 1) {
    const headers = splitRows[0].map((h, i) => h || `Column ${i + 1}`);
    const mapping = suggestTsvMapping(headers, customFields);
    const rawRows = splitRows.slice(1).map((cells) => {
      const row: Record<string, string> = {};
      for (let i = 0; i < headers.length; i++) {
        row[headers[i]] = cells[i] ?? '';
      }
      return row;
    });
    return buildDraftsFromSpreadsheetRows(rawRows, mapping);
  }

  // Positional TSV fallback: Group | Guest Name | Age | Phone | Email | Side
  const groups = new Map<string, ImportGroupDraft>();
  const order: ImportGroupDraft[] = [];

  for (const cells of splitRows) {
    if (cells.every((c) => !c)) continue;
    const colCount = cells.length;
    const groupName = colCount >= 2 ? (cells[0] || cells[1]) : cells[0];
    const guestNameRaw = colCount >= 2 ? (cells[1] || cells[0]) : cells[0];
    const ageRaw = colCount >= 3 ? cells[2] : '';
    const phone = colCount >= 4 ? cells[3] : '';
    const email = colCount >= 5 ? cells[4] : '';
    const side = colCount >= 6 ? cells[5] : '';

    const key = normalizeMatchText(groupName);
    let group = groups.get(key);
    if (!group) {
      group = {
        localId: nextLocalId('grp'),
        name: groupName,
        contactName: guestNameRaw,
        phone,
        email,
        side,
        customValues: {},
        guests: [],
        isDuplicate: false,
      };
      groups.set(key, group);
      order.push(group);
    } else {
      if (!group.phone && phone) group.phone = phone;
      if (!group.email && email) group.email = email;
      if (!group.side && side) group.side = side;
    }

    const parsedGuests = parsePersonToken(guestNameRaw);
    if (parsedGuests.length > 0) {
      parsedGuests[0].ageGroup = ageRaw ? parseAgeGroupValue(ageRaw) : parsedGuests[0].ageGroup;
      group.guests.push(...parsedGuests);
    }
  }

  return order.filter((g) => g.guests.length > 0);
}

function suggestTsvMapping(
  headers: string[],
  customFields: GuestCustomField[],
): Record<string, string | null> {
  const mapping: Record<string, string | null> = {
    group: null,
    guest_name: null,
    contact_name: null,
    phone: null,
    email: null,
    side: null,
    age_group: null,
    dietary_notes: null,
    is_plus_one: null,
  };
  const used = new Set<string>();

  const normalized = headers.map((header) => ({ header, norm: normalizeHeaderToken(header) }));
  for (const field of customFields) {
    const labelNorm = normalizeHeaderToken(field.label);
    const keyNorm = normalizeHeaderToken(field.key.replace(/_/g, ' '));
    const hit = normalized.find((h) => !used.has(h.header) && (h.norm === labelNorm || h.norm === keyNorm));
    if (hit) {
      mapping[`custom:${field.key}`] = hit.header;
      used.add(hit.header);
    }
  }

  const patterns: Array<[string, string[]]> = [
    ['group', ['group', 'grupo', 'family', 'familia', 'household', 'party']],
    ['guest_name', ['guest name', 'guest', 'full name', 'name', 'nome do convidado', 'convidado', 'nome', 'nombre']],
    ['contact_name', ['contact name', 'contact', 'contato', 'contacto']],
    ['phone', ['phone', 'whatsapp', 'telefone', 'celular', 'telefono', 'movil']],
    ['email', ['email', 'e mail', 'correo']],
    ['side', ['side', 'tag', 'lado', 'etiqueta']],
    ['age_group', ['age group', 'age', 'faixa etaria', 'idade', 'edad']],
    ['dietary_notes', ['dietary notes', 'dietary', 'allergies', 'restricoes', 'alergias', 'notas alimentarias']],
    ['is_plus_one', ['is plus one', 'plus one', 'acompanhante', 'acompanante']],
  ];

  for (const [key, tokens] of patterns) {
    const hit = normalized.find((h) => !used.has(h.header) && tokens.some((t) => h.norm === t || h.norm.includes(t)));
    if (hit) {
      mapping[key] = hit.header;
      used.add(hit.header);
    }
  }

  return mapping;
}

/**
 * Parses freeform Quick Paste text (households with colons, +1 suffixes, parenthetical age hints,
 * plain one-per-line names, and tab-separated rows copied from Excel/Google Sheets).
 */
export function parseQuickPaste(
  rawText: string,
  customFields: GuestCustomField[] = [],
): ImportGroupDraft[] {
  const lines = rawText
    .replace(/\r\n/g, '\n')
    .replace(/\r/g, '\n')
    .split('\n')
    .map((l) => l.trim())
    .filter((l) => l.length > 0);

  if (lines.length === 0) return [];

  // If the pasted text contains tabs, treat it as TSV pasted from Excel/Sheets.
  if (lines.some((l) => l.includes('\t'))) {
    return parseTsvPaste(lines, customFields);
  }

  const drafts: ImportGroupDraft[] = [];

  for (const line of lines) {
    const colonIdx = line.indexOf(':');
    if (colonIdx > 0) {
      const groupName = line.slice(0, colonIdx).trim();
      const membersPart = line.slice(colonIdx + 1).trim();
      const rawMembers = membersPart
        .split(/[,;]|\s+(?:e|and|y)\s+/i)
        .map((m) => m.trim())
        .filter((m) => m.length > 0);

      const guests = rawMembers.flatMap(parsePersonToken);
      if (groupName && guests.length > 0) {
        const firstNamed = guests.find((g) => !g.isPlusOne && g.fullName)?.fullName ?? '';
        drafts.push({
          localId: nextLocalId('grp'),
          name: groupName,
          contactName: firstNamed,
          phone: '',
          email: '',
          side: '',
          customValues: {},
          guests,
          isDuplicate: false,
        });
        continue;
      }
    }

    const guests = parsePersonToken(line);
    if (guests.length === 0) continue;

    const firstNamed = guests.find((g) => !g.isPlusOne && g.fullName)?.fullName ?? line;
    drafts.push({
      localId: nextLocalId('grp'),
      name: firstNamed,
      contactName: firstNamed,
      phone: '',
      email: '',
      side: '',
      customValues: {},
      guests,
      isDuplicate: false,
    });
  }

  return drafts;
}

/**
 * Groups parsed spreadsheet rows client-side according to the active column mapping
 * without requiring a round-trip re-upload when the user remaps columns.
 */
export function buildDraftsFromSpreadsheetRows(
  rawRows: Array<Record<string, string>>,
  mapping: Record<string, string | null | undefined>,
): ImportGroupDraft[] {
  const getCol = (row: Record<string, string>, key: string): string => {
    const header = mapping[key];
    if (!header) return '';
    return (row[header] ?? '').trim();
  };

  const customMappingEntries = Object.entries(mapping).filter(
    (entry): entry is [string, string] =>
      entry[0].startsWith('custom:') && typeof entry[1] === 'string' && entry[1].length > 0,
  );

  const byKey = new Map<string, ImportGroupDraft>();
  const ordered: ImportGroupDraft[] = [];

  for (const row of rawRows) {
    const rawGroup = getCol(row, 'group');
    const rawGuestName = getCol(row, 'guest_name');
    const rawContact = getCol(row, 'contact_name');
    const rawPhone = getCol(row, 'phone');
    const rawEmail = getCol(row, 'email');
    const rawSide = getCol(row, 'side');
    const rawAge = getCol(row, 'age_group');
    const rawDietary = getCol(row, 'dietary_notes');
    const rawPlusOne = getCol(row, 'is_plus_one');

    const isPlusOne = parseBooleanPlusOne(rawPlusOne);
    const hasGuestContent = rawGuestName.length > 0 || isPlusOne || rawGroup.length > 0;
    if (!hasGuestContent) continue;

    const groupName = rawGroup || rawGuestName || rawContact;
    if (!groupName) continue;

    const guestName = rawGuestName || (isPlusOne ? '' : rawGroup);
    const groupKey = normalizeMatchText(groupName);
    let draft = byKey.get(groupKey);

    if (!draft) {
      draft = {
        localId: nextLocalId('grp'),
        name: groupName,
        contactName: rawContact || (!isPlusOne ? guestName : ''),
        phone: rawPhone,
        email: rawEmail,
        side: rawSide,
        customValues: {},
        guests: [],
        isDuplicate: false,
      };
      byKey.set(groupKey, draft);
      ordered.push(draft);
    } else {
      if (!draft.contactName && rawContact) draft.contactName = rawContact;
      if (!draft.phone && rawPhone) draft.phone = rawPhone;
      if (!draft.email && rawEmail) draft.email = rawEmail;
      if (!draft.side && rawSide) draft.side = rawSide;
    }

    for (const [mappingKey, header] of customMappingEntries) {
      const customKey = mappingKey.slice('custom:'.length);
      const val = (row[header] ?? '').trim();
      if (val && !draft.customValues[customKey]) {
        draft.customValues[customKey] = val;
      }
    }

    draft.guests.push({
      localId: nextLocalId('guest'),
      fullName: guestName,
      ageGroup: parseAgeGroupValue(rawAge),
      isPlusOne,
      dietaryNotes: rawDietary,
    });
  }

  return ordered;
}

/**
 * Flags draft groups whose normalized name or phone digits (>= 7 digits) match existing groups.
 */
export function flagDuplicateDrafts(
  drafts: ImportGroupDraft[],
  existingGroups: GuestGroupResponse[],
): ImportGroupDraft[] {
  const existingNames = new Set<string>();
  const existingPhones = new Set<string>();

  for (const existing of existingGroups) {
    const normName = normalizeMatchText(existing.name);
    if (normName) existingNames.add(normName);
    const digits = normalizePhoneDigits(existing.phone);
    if (digits.length >= 7) existingPhones.add(digits);
  }

  return drafts.map((draft) => {
    const normName = normalizeMatchText(draft.name);
    const digits = normalizePhoneDigits(draft.phone);
    const nameMatch = normName.length > 0 && existingNames.has(normName);
    const phoneMatch = digits.length >= 7 && existingPhones.has(digits);
    const isDuplicate = nameMatch || phoneMatch;
    const duplicateReason =
      nameMatch && phoneMatch ? 'both' : nameMatch ? 'name' : phoneMatch ? 'phone' : undefined;

    return {
      ...draft,
      isDuplicate,
      duplicateReason,
    };
  });
}

export function toCommitGroupsPayload(drafts: ImportGroupDraft[]): ImportGuestGroupInput[] {
  return drafts
    .filter((d) => d.name.trim().length > 0 && d.guests.length > 0)
    .map((draft) => {
      const customValues: Record<string, string> = {};
      for (const [key, val] of Object.entries(draft.customValues)) {
        const trimmed = val.trim();
        if (trimmed) customValues[key] = trimmed;
      }

      return {
        name: draft.name.trim(),
        contactName: draft.contactName.trim() || null,
        phone: draft.phone.trim() || null,
        email: draft.email.trim() || null,
        side: draft.side.trim() || null,
        customValues,
        guests: draft.guests.map((g) => ({
          fullName: g.isPlusOne ? g.fullName.trim() : g.fullName.trim(),
          ageGroup: g.ageGroup,
          isPlusOne: g.isPlusOne,
          dietaryNotes: g.dietaryNotes.trim() || null,
        })),
      };
    });
}
