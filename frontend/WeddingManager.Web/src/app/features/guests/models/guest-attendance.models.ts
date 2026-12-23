import type { TranslationKey } from '../../../core/i18n/i18n.types';

/** Age classification matching backend `AgeGroup`. */
export enum AgeGroup {
  Adult = 1,
  Child = 2,
  Infant = 3,
}

/** Attendance confirmation status matching backend `AttendanceStatus`. */
export enum AttendanceStatus {
  Pending = 1,
  Confirmed = 2,
  Declined = 3,
}

/** Provenance matching backend `ResponseSource`. */
export enum ResponseSource {
  GuestLink = 1,
  Manual = 2,
}

export interface GuestInput {
  id?: string | null;
  fullName: string;
  ageGroup: AgeGroup;
  isPlusOne: boolean;
  dietaryNotes?: string | null;
}

export interface GuestResponse {
  id: string;
  fullName: string;
  ageGroup: AgeGroup;
  attendanceStatus: AttendanceStatus;
  responseSource?: ResponseSource | null;
  updatedByUserId?: string | null;
  updatedByUserName?: string | null;
  dietaryNotes?: string | null;
  isPlusOne: boolean;
  displayOrder: number;
  respondedAt?: string | null;
}

export interface UpsertGuestGroupRequest {
  name: string;
  contactName?: string | null;
  phone?: string | null;
  email?: string | null;
  side?: string | null;
  customValues?: Record<string, string>;
  guests: GuestInput[];
}

export interface GuestGroupResponse {
  id: string;
  weddingId: string;
  name: string;
  contactName?: string | null;
  phone?: string | null;
  email?: string | null;
  side?: string | null;
  confirmCode: string;
  inviteSentAt?: string | null;
  lastRespondedAt?: string | null;
  guestNote?: string | null;
  customValues: Record<string, string>;
  createdAt: string;
  guests: GuestResponse[];
}

export interface SetInviteSentRequest {
  isSent: boolean;
}

export interface UpdateGuestStatusRequest {
  status: AttendanceStatus;
  fullName?: string | null;
  dietaryNotes?: string | null;
}

export interface GuestCustomField {
  id: string;
  key: string;
  label: string;
  defaultValue?: string | null;
  displayOrder: number;
}

export interface UpsertGuestCustomFieldRequest {
  label: string;
  defaultValue?: string | null;
}

export interface AttendanceSettings {
  confirmEnabled: boolean;
  confirmDeadline?: string | null;
  confirmMessage?: string | null;
  allowEditsBeforeDeadline: boolean;
  defaultPhoneCountryCode?: string | null;
  effectivePhoneCountryCode: string;
  defaultLanguage: string;
  inviteMessageTemplate?: string | null;
  reminderMessageTemplate?: string | null;
  effectiveInviteTemplate: string;
  effectiveReminderTemplate: string;
}

export interface UpdateAttendanceSettingsRequest {
  confirmEnabled: boolean;
  confirmDeadline?: string | null;
  confirmMessage?: string | null;
  allowEditsBeforeDeadline: boolean;
  defaultPhoneCountryCode?: string | null;
  inviteMessageTemplate?: string | null;
  reminderMessageTemplate?: string | null;
}

export interface GuestAttendanceSummary {
  totalGroups: number;
  sentGroups: number;
  invitedCount: number;
  confirmedCount: number;
  pendingCount: number;
  declinedCount: number;
  confirmedAdults: number;
  confirmedChildren: number;
  confirmedInfants: number;
  dietaryNotesCount: number;
}

export interface GuestWorkspaceResponse {
  summary: GuestAttendanceSummary;
  groups: GuestGroupResponse[];
  customFields: GuestCustomField[];
  settings: AttendanceSettings;
}

export interface PublicConfirmGuest {
  id: string;
  fullName: string;
  ageGroup: AgeGroup;
  attendanceStatus: AttendanceStatus;
  isPlusOne: boolean;
  dietaryNotes?: string | null;
}

export interface PublicConfirmResponse {
  weddingName: string;
  weddingDate: string;
  location: string;
  defaultLanguage: string;
  confirmEnabled: boolean;
  confirmDeadline?: string | null;
  confirmMessage?: string | null;
  allowEditsBeforeDeadline: boolean;
  canEdit: boolean;
  closedReason?: 'disabled' | 'deadline_passed' | 'already_submitted' | string | null;
  groupName: string;
  contactName?: string | null;
  guestNote?: string | null;
  lastRespondedAt?: string | null;
  guests: PublicConfirmGuest[];
}

export interface SubmitPublicConfirmGuest {
  id: string;
  attendanceStatus: AttendanceStatus;
  fullName?: string | null;
  dietaryNotes?: string | null;
}

export interface SubmitPublicConfirmRequest {
  guestNote?: string | null;
  guests: SubmitPublicConfirmGuest[];
}

export type MessageSegment =
  | { type: 'text'; value: string }
  | { type: 'token'; key: string; isCustom: boolean };

export interface RenderedMessagePart {
  kind: 'text' | 'token' | 'missing';
  text: string;
  key?: string;
}

export interface RenderedMessageResult {
  plain: string;
  parts: RenderedMessagePart[];
  missingCustomFields: GuestCustomField[];
}

export interface BuiltInFieldMeta {
  key: string;
  labelKey: TranslationKey;
}

export const CUSTOM_TOKEN_PREFIX = 'custom:';

export const BUILT_IN_MESSAGE_FIELDS: readonly BuiltInFieldMeta[] = [
  { key: 'contact_name', labelKey: 'guestsEditor.field.contact_name' },
  { key: 'group_name', labelKey: 'guestsEditor.field.group_name' },
  { key: 'guest_names', labelKey: 'guestsEditor.field.guest_names' },
  { key: 'confirm_link', labelKey: 'guestsEditor.field.confirm_link' },
  { key: 'wedding_name', labelKey: 'guestsEditor.field.wedding_name' },
  { key: 'wedding_date', labelKey: 'guestsEditor.field.wedding_date' },
  { key: 'venue', labelKey: 'guestsEditor.field.venue' },
  { key: 'reply_deadline', labelKey: 'guestsEditor.field.reply_deadline' },
];

export const BUILT_IN_KEY_SET: ReadonlySet<string> = new Set(
  BUILT_IN_MESSAGE_FIELDS.map((f) => f.key),
);

export type MessageTemplateKind = 'invite' | 'reminder';

export type ImportFieldKey =
  | 'group'
  | 'guest_name'
  | 'contact_name'
  | 'phone'
  | 'email'
  | 'side'
  | 'age_group'
  | 'dietary_notes'
  | 'is_plus_one'
  | `custom:${string}`;

export interface ParsedSpreadsheetResponse {
  headers: string[];
  suggestedMapping: Record<string, string | null>;
  rawRows: Array<Record<string, string>>;
  warnings: string[];
  totalRowCount: number;
}

export interface ImportGuestGroupInput {
  name: string;
  contactName?: string | null;
  phone?: string | null;
  email?: string | null;
  side?: string | null;
  customValues?: Record<string, string>;
  guests: GuestInput[];
}

export type DuplicatePolicy = 'skip' | 'create';

export interface CommitGuestImportRequest {
  duplicatePolicy: DuplicatePolicy;
  groups: ImportGuestGroupInput[];
}

export interface CommitGuestImportResult {
  createdGroupsCount: number;
  createdGuestsCount: number;
  skippedGroupsCount: number;
  summary: GuestAttendanceSummary;
}

export type GuestExportFormat = 'xlsx' | 'csv';

export interface GuestExportFilters {
  status?: 'all' | 'confirmed' | 'pending' | 'declined';
  delivery?: 'all' | 'sent' | 'not_sent';
  side?: string;
  dietaryOnly?: boolean;
}

