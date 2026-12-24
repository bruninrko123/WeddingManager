import {
  buildConfirmUrl,
  buildWhatsAppUrl,
  formatDateOnlyForLang,
  formatGuestNames,
  getLocalizedMessageLabels,
  getMissingCustomFieldsForGroup,
  normalizePhoneForWhatsApp,
  parseTemplateToSegments,
  renderTemplatePreview,
  resolveMessageRenderLanguage,
  serializeSegmentsToTemplate,
} from './guest-message.utils';
import {
  AgeGroup,
  AttendanceStatus,
  GuestCustomField,
  GuestGroupResponse,
} from '../models/guest-attendance.models';

describe('guest-message.utils', () => {
  const sampleGroup: GuestGroupResponse = {
    id: 'g1',
    weddingId: 'w1',
    name: 'Oliveira Family',
    contactName: 'Maria',
    phone: '(11) 98765-4321',
    confirmCode: 'abc123Code',
    customValues: { dress_color: 'Terracotta' },
    createdAt: '2026-01-01T00:00:00Z',
    guests: [
      {
        id: 'p1',
        fullName: 'Carlos Oliveira',
        ageGroup: AgeGroup.Adult,
        attendanceStatus: AttendanceStatus.Pending,
        isPlusOne: false,
        displayOrder: 0,
      },
      {
        id: 'p2',
        fullName: 'Maria Oliveira',
        ageGroup: AgeGroup.Adult,
        attendanceStatus: AttendanceStatus.Pending,
        isPlusOne: false,
        displayOrder: 1,
      },
      {
        id: 'p3',
        fullName: '',
        ageGroup: AgeGroup.Adult,
        attendanceStatus: AttendanceStatus.Pending,
        isPlusOne: true,
        displayOrder: 2,
      },
    ],
  };

  const customFields: GuestCustomField[] = [
    { id: 'f1', key: 'dress_color', label: 'Dress color', displayOrder: 0 },
    { id: 'f2', key: 'shuttle', label: 'Shuttle time', displayOrder: 1 },
  ];

  it('normalizes local phone numbers with default country code and builds wa.me URLs', () => {
    expect(normalizePhoneForWhatsApp('(11) 98765-4321', '55')).toBe('5511987654321');
    expect(normalizePhoneForWhatsApp('+55 11 98765-4321', '55')).toBe('5511987654321');
    expect(normalizePhoneForWhatsApp('', '55')).toBe('');

    expect(buildWhatsAppUrl('(11) 98765-4321', 'Hi there!', '55')).toBe(
      'https://wa.me/5511987654321?text=Hi%20there!',
    );
    expect(buildWhatsAppUrl('', 'Hi there!', '55')).toBe(
      'https://wa.me/?text=Hi%20there!',
    );
  });

  it('builds confirm URL safely', () => {
    expect(buildConfirmUrl('abc 123', 'https://wedpilot.app')).toBe(
      'https://wedpilot.app/confirm/abc%20123',
    );
  });

  it('formats guest names with localized conjunctions and unnamed +1 fallback', () => {
    expect(formatGuestNames(sampleGroup.guests, 'en', 'your guest')).toBe(
      'Carlos Oliveira, Maria Oliveira, and your guest',
    );
    expect(formatGuestNames(sampleGroup.guests, 'pt-BR', 'seu acompanhante')).toBe(
      'Carlos Oliveira, Maria Oliveira e seu acompanhante',
    );
    expect(formatGuestNames(sampleGroup.guests, 'es', 'tu acompañante')).toBe(
      'Carlos Oliveira, Maria Oliveira y tu acompañante',
    );
  });

  it('formats DateOnly strings without shifting day across timezones', () => {
    expect(formatDateOnlyForLang('2027-10-17', 'en')).toContain('17');
    expect(formatDateOnlyForLang('2027-10-17', 'pt-BR')).toContain('17');
    expect(formatDateOnlyForLang('2027-10-17', 'es')).toContain('17');
  });

  it('round-trips internal templates to segments and back', () => {
    const raw = 'Hi {{contact_name}}! Wear {{custom:dress_color}} at {{venue}}.';
    const segments = parseTemplateToSegments(raw);
    expect(segments.some((s) => s.type === 'token' && s.key === 'contact_name' && !s.isCustom)).toBe(true);
    expect(segments.some((s) => s.type === 'token' && s.key === 'dress_color' && s.isCustom)).toBe(true);
    expect(serializeSegmentsToTemplate(segments)).toBe(raw);
  });

  it('renders preview without leaking raw token syntax and detects missing custom details', () => {
    const raw = 'Hi {{contact_name}}! Color: {{custom:dress_color}}. Bus: {{custom:shuttle}}.';
    const result = renderTemplatePreview(
      parseTemplateToSegments(raw),
      sampleGroup,
      { name: 'Ana & Pedro', weddingDate: '2027-10-17', location: 'Fazenda' },
      { confirmDeadline: '2027-09-01' },
      customFields,
      'en',
      {
        andWord: 'and',
        plusOneFallback: 'your guest',
        deadlineFallback: 'soon',
        missingLabel: (label) => `[${label} needed]`,
      },
      'https://wedpilot.app',
    );

    expect(result.plain).toContain('Maria');
    expect(result.plain).toContain('Terracotta');
    expect(result.plain).not.toContain('{{');
    expect(result.plain).not.toContain('}}');
    expect(result.missingCustomFields.map((f) => f.key)).toEqual(['shuttle']);

    const missing = getMissingCustomFieldsForGroup(raw, sampleGroup, customFields);
    expect(missing.map((f) => f.key)).toEqual(['shuttle']);
  });

  it('honors explicit andWord conjunction and resolves render language and labels consistently', () => {
    const couple = sampleGroup.guests.slice(0, 2);
    expect(formatGuestNames(couple, 'en', 'your guest', 'e')).toBe(
      'Carlos Oliveira e Maria Oliveira',
    );
    expect(formatGuestNames(sampleGroup.guests, 'en', 'seu acompanhante', 'e')).toBe(
      'Carlos Oliveira, Maria Oliveira e seu acompanhante',
    );

    const rendered = renderTemplatePreview(
      parseTemplateToSegments('Os convidados são: {{guest_names}}'),
      { ...sampleGroup, guests: couple },
      { name: 'Ana & Pedro', weddingDate: '2027-10-17', location: 'Fazenda' },
      { confirmDeadline: '2027-09-01' },
      [],
      'en',
      {
        andWord: 'e',
        plusOneFallback: 'seu acompanhante',
        deadlineFallback: 'em breve',
        missingLabel: (label) => `[falta ${label}]`,
      },
      'https://wedpilot.app',
    );
    expect(rendered.plain).toBe('Os convidados são: Carlos Oliveira e Maria Oliveira');

    // Custom message edited in pt-BR UI on an 'en' wedding uses pt-BR
    expect(resolveMessageRenderLanguage('en', 'pt-BR', true)).toBe('pt-BR');
    // Default template on an 'en' wedding keeps 'en'
    expect(resolveMessageRenderLanguage('en', 'pt-BR', false)).toBe('en');
    // Explicit wedding language 'pt-BR' stays 'pt-BR' even when UI is 'en'
    expect(resolveMessageRenderLanguage('pt-BR', 'en', false)).toBe('pt-BR');

    const mappedLabels = getLocalizedMessageLabels('pt-BR', 'en', {
      andWord: 'and',
      plusOneFallback: 'your guest',
      deadlineFallback: 'soon',
      missingLabel: (label) => `[${label} needed]`,
    });
    expect(mappedLabels.andWord).toBe('e');
    expect(mappedLabels.plusOneFallback).toBe('seu acompanhante');
    expect(mappedLabels.deadlineFallback).toBe('em breve');
    expect(mappedLabels.missingLabel('Table')).toBe('[Table needed]');
  });
});
