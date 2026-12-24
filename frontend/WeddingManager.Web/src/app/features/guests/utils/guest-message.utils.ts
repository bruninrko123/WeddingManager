import { formatDate } from '@angular/common';
import { type AppLanguage, normalizeLanguage } from '../../../core/i18n/i18n.types';
import {
  AttendanceSettings,
  CUSTOM_TOKEN_PREFIX,
  GuestCustomField,
  GuestGroupResponse,
  GuestResponse,
  MessageSegment,
  RenderedMessagePart,
  RenderedMessageResult,
} from '../models/guest-attendance.models';

export interface WeddingMessageContext {
  name: string;
  weddingDate: string;
  location: string;
}

export interface MessageRenderLabels {
  andWord: string;
  plusOneFallback: string;
  deadlineFallback: string;
  missingLabel: (label: string) => string;
}

const TOKEN_REGEX = /\{\{((?:custom:)?[a-z0-9_]+)\}\}/gi;

/**
 * Strips non-digits and prepends `defaultCountryCode` when a phone number looks local.
 */
export function normalizePhoneForWhatsApp(
  phone: string | null | undefined,
  defaultCountryCode: string | null | undefined,
): string {
  const digits = (phone ?? '').replace(/\D/g, '');
  if (!digits) {
    return '';
  }

  const trimmedCountry = (defaultCountryCode ?? '').replace(/\D/g, '');
  if (!trimmedCountry) {
    return digits;
  }

  // Already has international prefix (00...) or looks like full E.164 length with matching code.
  if (digits.startsWith('00') && digits.length > 10) {
    return digits.slice(2);
  }

  if (digits.startsWith(trimmedCountry) && digits.length >= trimmedCountry.length + 9) {
    return digits;
  }

  if (digits.length >= 12) {
    return digits;
  }

  return `${trimmedCountry}${digits}`;
}

/**
 * Builds a `https://wa.me/` share URL with encoded message text.
 */
export function buildWhatsAppUrl(
  phone: string | null | undefined,
  message: string,
  defaultCountryCode: string | null | undefined,
): string {
  const normalizedPhone = normalizePhoneForWhatsApp(phone, defaultCountryCode);
  const encoded = encodeURIComponent(message);
  return normalizedPhone
    ? `https://wa.me/${normalizedPhone}?text=${encoded}`
    : `https://wa.me/?text=${encoded}`;
}

/**
 * Builds the public `/confirm/:code` URL for a guest group.
 */
export function buildConfirmUrl(confirmCode: string, origin?: string): string {
  const resolvedOrigin =
    origin ?? (typeof window !== 'undefined' ? window.location.origin : '');
  return `${resolvedOrigin}/confirm/${encodeURIComponent(confirmCode)}`;
}

/**
 * Formats a `YYYY-MM-DD` DateOnly string safely using UTC so negative-UTC timezones never shift the day.
 */
export function formatDateOnlyForLang(
  dateOnlyStr: string | null | undefined,
  lang: AppLanguage,
): string {
  if (!dateOnlyStr) {
    return '';
  }

  const match = /^(\d{4})-(\d{2})-(\d{2})/.exec(dateOnlyStr.trim());
  if (!match) {
    return dateOnlyStr;
  }

  const [, year, month, day] = match;
  const safeDate = new Date(Date.UTC(Number(year), Number(month) - 1, Number(day), 12, 0, 0));
  try {
    return formatDate(safeDate, 'mediumDate', lang, 'UTC');
  } catch {
    return dateOnlyStr;
  }
}

/**
 * Determines which language should be used when rendering message tokens (dates, conjunctions, fallbacks).
 * Falls back to the planner's UI language when a custom message is edited on a legacy/default `'en'` wedding
 * while the UI is in `'pt-BR'` or `'es'`.
 */
export function resolveMessageRenderLanguage(
  weddingDefaultLanguage: string | null | undefined,
  uiLanguage: AppLanguage,
  hasCustomTemplate: boolean,
): AppLanguage {
  const normalizedWedding = normalizeLanguage(weddingDefaultLanguage);
  if (hasCustomTemplate && (!normalizedWedding || normalizedWedding === 'en') && uiLanguage !== 'en') {
    return uiLanguage;
  }
  return normalizedWedding ?? uiLanguage;
}

/**
 * Ensures message conjunction/fallback words match the rendered message language even when the planner's
 * UI language differs (e.g., an English planner sending a Portuguese default template).
 */
export function getLocalizedMessageLabels(
  lang: AppLanguage,
  uiLanguage: AppLanguage,
  uiLabels: MessageRenderLabels,
): MessageRenderLabels {
  if (lang === uiLanguage) {
    return uiLabels;
  }

  switch (lang) {
    case 'pt-BR':
      return {
        ...uiLabels,
        andWord: 'e',
        plusOneFallback: 'seu acompanhante',
        deadlineFallback: 'em breve',
      };
    case 'es':
      return {
        ...uiLabels,
        andWord: 'y',
        plusOneFallback: 'tu acompañante',
        deadlineFallback: 'pronto',
      };
    default:
      return {
        ...uiLabels,
        andWord: 'and',
        plusOneFallback: 'your guest',
        deadlineFallback: 'soon',
      };
  }
}

/**
 * Formats guest names with localized conjunctions (`and` / `e` / `y`), handling unnamed `+1` gracefully.
 */
export function formatGuestNames(
  guests: ReadonlyArray<Pick<GuestResponse, 'fullName' | 'isPlusOne'>>,
  lang: AppLanguage,
  plusOneFallback = 'your guest',
  andWord?: string,
): string {
  const names = guests
    .map((g) => {
      const trimmed = (g.fullName ?? '').trim();
      if (trimmed) return trimmed;
      return g.isPlusOne ? plusOneFallback : '';
    })
    .filter((name) => name.length > 0);

  if (names.length === 0) return '';
  if (names.length === 1) return names[0];

  const conjunction = andWord?.trim() || (lang === 'pt-BR' ? 'e' : lang === 'es' ? 'y' : 'and');
  if (names.length === 2) {
    return `${names[0]} ${conjunction} ${names[1]}`;
  }

  const leading = names.slice(0, -1).join(', ');
  const last = names[names.length - 1];
  return lang === 'en' && conjunction === 'and'
    ? `${leading}, ${conjunction} ${last}`
    : `${leading} ${conjunction} ${last}`;
}

/**
 * Converts an internal serialized template (`{{contact_name}}`, `{{custom:dress_color}}`)
 * into visual segments for the pill-token editor.
 */
export function parseTemplateToSegments(template: string | null | undefined): MessageSegment[] {
  if (!template) {
    return [];
  }

  const segments: MessageSegment[] = [];
  let lastIndex = 0;
  TOKEN_REGEX.lastIndex = 0;

  let match: RegExpExecArray | null;
  while ((match = TOKEN_REGEX.exec(template)) !== null) {
    if (match.index > lastIndex) {
      segments.push({ type: 'text', value: template.slice(lastIndex, match.index) });
    }

    const rawKey = match[1].toLowerCase();
    if (rawKey.startsWith(CUSTOM_TOKEN_PREFIX)) {
      segments.push({
        type: 'token',
        key: rawKey.slice(CUSTOM_TOKEN_PREFIX.length),
        isCustom: true,
      });
    } else {
      segments.push({
        type: 'token',
        key: rawKey,
        isCustom: false,
      });
    }

    lastIndex = match.index + match[0].length;
  }

  if (lastIndex < template.length) {
    segments.push({ type: 'text', value: template.slice(lastIndex) });
  }

  return segments;
}

/**
 * Serializes visual editor segments back into the internal API/DB template format.
 */
export function serializeSegmentsToTemplate(segments: ReadonlyArray<MessageSegment>): string {
  return segments
    .map((seg) => {
      if (seg.type === 'text') {
        return seg.value;
      }
      const tokenName = seg.isCustom ? `${CUSTOM_TOKEN_PREFIX}${seg.key}` : seg.key;
      return `{{${tokenName}}}`;
    })
    .join('');
}

/**
 * Returns default localized templates matching backend `GuestMessageTemplateDefaults`.
 */
export function getDefaultTemplate(
  kind: 'invite' | 'reminder',
  lang: AppLanguage,
): string {
  if (kind === 'reminder') {
    switch (lang) {
      case 'pt-BR':
        return 'Oi {{contact_name}}, passando para lembrar com carinho da confirmação de presença para {{wedding_name}} em {{wedding_date}}.\n\nSe puder responder até {{reply_deadline}}, acesse seu link pessoal:\n{{confirm_link}}';
      case 'es':
        return 'Hola {{contact_name}}, te recordamos con cariño confirmar tu asistencia para {{wedding_name}} el {{wedding_date}}.\n\nSi puedes responder antes del {{reply_deadline}}, usa tu enlace personal:\n{{confirm_link}}';
      default:
        return 'Hi {{contact_name}}, just a warm reminder to confirm attendance for {{wedding_name}} on {{wedding_date}}.\n\nPlease reply by {{reply_deadline}} using your personal link:\n{{confirm_link}}';
    }
  }

  switch (lang) {
    case 'pt-BR':
      return 'Olá {{contact_name}}! Estamos muito felizes em convidar {{guest_names}} para celebrar {{wedding_name}} no dia {{wedding_date}}, em {{venue}}.\n\nPor favor, confirme quem poderá comparecer até {{reply_deadline}} pelo seu link pessoal:\n{{confirm_link}}';
    case 'es':
      return '¡Hola {{contact_name}}! Nos hace mucha ilusión invitar a {{guest_names}} a celebrar {{wedding_name}} el {{wedding_date}} en {{venue}}.\n\nPor favor, confirma quién asistirá antes del {{reply_deadline}} en tu enlace personal:\n{{confirm_link}}';
    default:
      return 'Hi {{contact_name}}! We would love to celebrate {{wedding_name}} with {{guest_names}} on {{wedding_date}} at {{venue}}.\n\nPlease let us know who can make it by {{reply_deadline}} using your personal link:\n{{confirm_link}}';
  }
}

/**
 * Renders visual message segments for a specific guest group without ever leaking raw `{{token}}` syntax.
 */
export function renderTemplatePreview(
  segments: ReadonlyArray<MessageSegment>,
  group: GuestGroupResponse | null,
  wedding: WeddingMessageContext,
  settings: Pick<AttendanceSettings, 'confirmDeadline'>,
  customFields: ReadonlyArray<GuestCustomField>,
  lang: AppLanguage,
  labels: MessageRenderLabels,
  origin?: string,
): RenderedMessageResult {
  const customByKey = new Map(customFields.map((f) => [f.key.toLowerCase(), f]));
  const missingSeen = new Set<string>();
  const missingCustomFields: GuestCustomField[] = [];
  const parts: RenderedMessagePart[] = [];
  let plain = '';

  const weddingDateText = formatDateOnlyForLang(wedding.weddingDate, lang);
  const deadlineText = settings.confirmDeadline
    ? formatDateOnlyForLang(settings.confirmDeadline, lang)
    : labels.deadlineFallback;

  const builtInValues: Record<string, string> = {
    contact_name:
      group?.contactName?.trim() ||
      group?.guests[0]?.fullName?.trim() ||
      group?.name ||
      '',
    group_name: group?.name ?? '',
    guest_names: group
      ? formatGuestNames(group.guests, lang, labels.plusOneFallback, labels.andWord)
      : '',
    confirm_link: group ? buildConfirmUrl(group.confirmCode, origin) : '',
    wedding_name: wedding.name,
    wedding_date: weddingDateText,
    venue: wedding.location,
    reply_deadline: deadlineText,
  };

  for (const seg of segments) {
    if (seg.type === 'text') {
      parts.push({ kind: 'text', text: seg.value });
      plain += seg.value;
      continue;
    }

    if (seg.isCustom) {
      const field = customByKey.get(seg.key.toLowerCase());
      const groupVal = group?.customValues?.[seg.key]?.trim() ?? '';
      const defaultVal = field?.defaultValue?.trim() ?? '';
      const resolved = groupVal || defaultVal;

      if (resolved) {
        parts.push({ kind: 'token', text: resolved, key: seg.key });
        plain += resolved;
      } else if (field) {
        if (!missingSeen.has(field.key)) {
          missingSeen.add(field.key);
          missingCustomFields.push(field);
        }
        const placeholder = labels.missingLabel(field.label);
        parts.push({ kind: 'missing', text: placeholder, key: field.key });
        plain += '';
      }
      continue;
    }

    const value = builtInValues[seg.key] ?? '';
    if (value) {
      parts.push({ kind: 'token', text: value, key: seg.key });
      plain += value;
    }
  }

  // Tidy accidental double spaces left when an optional/missing value resolves empty.
  plain = plain.replace(/[ \t]{2,}/g, ' ').replace(/[ \t]+([,.;:!?])/g, '$1').trim();

  return { plain, parts, missingCustomFields };
}

/**
 * Returns the custom fields referenced by `template` that are blank (and have no default) for `group`.
 */
export function getMissingCustomFieldsForGroup(
  template: string | null | undefined,
  group: GuestGroupResponse,
  customFields: ReadonlyArray<GuestCustomField>,
): GuestCustomField[] {
  if (!template) {
    return [];
  }

  const segments = parseTemplateToSegments(template);
  const customByKey = new Map(customFields.map((f) => [f.key.toLowerCase(), f]));
  const missing: GuestCustomField[] = [];
  const seen = new Set<string>();

  for (const seg of segments) {
    if (seg.type !== 'token' || !seg.isCustom) continue;
    const field = customByKey.get(seg.key.toLowerCase());
    if (!field || seen.has(field.key)) continue;

    const groupVal = group.customValues?.[field.key]?.trim() ?? '';
    const defaultVal = field.defaultValue?.trim() ?? '';
    if (!groupVal && !defaultVal) {
      seen.add(field.key);
      missing.push(field);
    }
  }

  return missing;
}
