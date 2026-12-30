// Calls to the server. Same origin only; the session is a cookie the browser sends by itself.
import { adminListQuery } from "./adminTables.ts";
import type { LoginMode } from "./loginGuide.ts";
import type { PolicyValues } from "./oauthPolicy.ts";
import { createCaller } from "./caller.ts";
import type { Cleared, Message, Page } from "./messages.ts";
import type { PublicNumbers, ShowcaseBot, ShownPicture } from "./pages.ts";
import type { BuilderBot, BuilderState, NewToken, Setting } from "./panels.ts";

export { ApiError } from "./caller.ts";

export interface ButtonIcon {
  name: string;
  tint: boolean;
  url: string;
}

export interface OwnerIcon extends ButtonIcon {
  updated_at: string;
}

export interface OwnerIcons {
  version: number;
  max: number;
  max_kb: number;
  icons: OwnerIcon[];
}

export interface User {
  id: number;
  name: string;
  username: string | null;
  /** AUTH-04: null for a user who logged in only by SMS. */
  email: string | null;
  has_password: boolean;
  /** AUTH-26: false for a level 1 (email only) user, who cannot build bots yet. */
  has_phone: boolean;
  /** AUTH-18 */
  admin: boolean;
  /** AUTH-19 */
  builder: BuilderState;
  /** AUTH-30 */
  has_github: boolean;
  /** AUTH-37: the second factor (TOTP) is on. */
  totp?: boolean;
  /** AUTH-48: a number or address written but not proven yet. The proven ones are has_phone and email. */
  unverified_phone?: string | null;
  unverified_email?: string | null;
  /** AUTH-47 */
  first_name?: string | null;
  last_name?: string | null;
  national_id?: string | null;
}

/** AUTH-51: what a new account gives at its first code login besides the name. */
export interface SignupFields {
  username: string;
  password: string;
  /** After an SMS code. */
  email?: string;
  /** After an email code. */
  phone?: string;
}

/** AUTH-31: one side of a merge. */
export interface MergeSide {
  id: number;
  name: string;
  bots: number;
  sites: number;
  keys: number;
  chats: number;
}

/** AUTH-31 to AUTH-33: the merge question. */
export interface MergePlan {
  way: "phone" | "email" | "github";
  keep: "this" | "other";
  this: MergeSide;
  other: MergeSide;
  /** SEC-15: "admin" when both sides are admins. */
  refusal: "merge_conflict" | "suspended" | "admin" | null;
  field: "phone" | "email" | "github" | null;
  /** SEC-15: one side is an admin, so "Merge" needs the admin's TOTP or recovery code; the admin's account is kept. */
  needs_code: boolean;
}

/** NTF-12: one notice under the bell (CLI-96). `link` is a path on this site, or null. */
export interface Notice {
  id: number;
  title: string;
  text: string;
  link: string | null;
  at: string;
  read: boolean;
}

/** NTF-12: a page of the inbox, newest first; `more`: older notices wait. */
export interface InboxPage {
  notices: Notice[];
  unread: number;
  more: boolean;
}

/** ADM-11 */
export interface AdminUser {
  id: number;
  phone: string | null;
  email: string | null;
  name: string;
  username: string | null;
  created_at: string;
  builder: BuilderState;
  builder_requested_at: string | null;
  suspended: boolean;
  /** ADM-11: how many bots the user owns, and the last use of a session. */
  bots?: number;
  last_active_at?: string | null;
}

/** ADM-12 */
export interface AdminBot {
  id: number;
  username: string;
  name: string;
  owner_user_id: number;
  created_at: string;
  last_seen_at: string | null;
  suspended: boolean;
  /** ADM-12: the people who started its chat. */
  users?: number;
}

/** ADM-13: an entry that waits for review. */
/** CLI-82: the counts of the admin overview (ADM-19). */
/** ADM-25: the numbers of one day, or of all time (`day` is null). */
export interface StatsDay {
  day: string | null;
  views: number;
  visitors: number;
  users: number;
  bots: number;
  sites: number;
  demos: number;
}

/** ADM-25 */
export interface SiteStats {
  time_zone: string;
  today: string;
  days: StatsDay[];
  totals: StatsDay;
  top_pages: { path: string; views: number }[];
}

/** ADM-26, ADM-27: the steps in order; `stuck` only when a step was asked for. */
export interface Funnel {
  steps: { step: FunnelStep; users: number }[];
  stuck: AdminUser[] | null;
}

export type FunnelStep = "joined" | "phone" | "made" | "connected" | "used";

export interface AdminOverview {
  users: number;
  users_new_7d: number;
  bots: number;
  bots_online: number;
  builder_requests: number;
  showcase_requests: number;
  unread_messages: number;
  sites_online: number;
}

/** ADM-30: one agent version and channel; ADM-31: a halted version is no longer offered. */
export interface AgentUpdate {
  version: string;
  channel: string;
  tries: number;
  successes: number;
  failure_percent: number;
  halted: boolean;
  /** ADM-32: offered to everyone, not only to beta users. */
  public: boolean;
}

/** AUTH-37: a login that needs the second factor answers this instead of the user; `totpLogin` finishes it. */
export interface TotpStep {
  totp_required: true;
  ticket: string;
}

/** AUTH-37: what a login answers: the user, or the second-factor step. */
export type LoginAnswer = User | TotpStep;

export interface ShowcaseRequest {
  bot_id: number;
  username: string;
  name: string;
  owner_user_id: number;
  suspended: boolean;
  description: string;
  category: string;
  icon: boolean;
  updated_at: string;
}

/** ADM-41: one picture for both languages, or one for each. */
export type PictureSlot = "both" | "fa" | "en";

/** ADM-41: the pictures an entry has from now on, each new (base64) or a present one; an unnamed one is gone. */
export type PicturesChange = Partial<Record<PictureSlot, { data: string } | { keep: PictureSlot }>>;

/** ADM-36: a site or game of the showcase, in both languages, each with the picture it shows. */
export interface ShowcaseText { name: string; line: string; alt: string }
export interface ShowcaseItem {
  id: number;
  kind: "site" | "game";
  address: string;
  fa: ShowcaseText & ShownPicture;
  en: ShowcaseText & ShownPicture;
  pictures: PictureSlot[];
}

/** ADM-39: a listed bot; ADM-40: an own bot that can be added. */
export type ShowcaseListedBot = Omit<ShowcaseBot, "icon"> & { suspended: boolean; pictures: PictureSlot[] };

/** ADM-37, ADM-39, ADM-40: the whole showcase, as the admin's page draws it after each change. */
export interface ShowcaseList {
  entries: ShowcaseItem[];
  bots: ShowcaseListedBot[];
  own_bots: ShowcaseListedBot[];
  categories: string[];
  limits: { name: number; text: number; picture_kb: number };
}

/** ADM-37: no pictures keeps the present ones. */
export type ShowcaseDraft = Pick<ShowcaseItem, "kind" | "address"> & { fa: ShowcaseText; en: ShowcaseText; pictures: PicturesChange | null };

/** ADM-10 */
export interface AccessRow {
  id: number;
  actor: "user" | "bot" | "phone" | "email";
  actor_id: number | null;
  phone: string | null;
  email: string | null;
  address: string;
  port: number | null;
  at: string;
}

/** ADM-17 */
export interface ContactMessage {
  id: number;
  user_id: number | null;
  email: string;
  text: string;
  address: string;
  port: number | null;
  at: string;
  read: boolean;
}

export interface SupportTopic {
  id: number;
  subject: string | null;
  preview: string;
  updated_at: string;
  resolved: boolean;
  unread: boolean;
  user_id: number | null;
  email: string | null;
}

export interface SupportMessage { id: number | null; text: string; at: string; from_support: boolean }
export interface SupportHistory {
  id: number;
  subject: string | null;
  read: boolean;
  resolved: boolean;
  before: number | null;
  sender: { user_id: number | null; email: string; guest_verified_at: string | null } | null;
  messages: SupportMessage[];
}
export interface SupportChallenge { id: string; image_url: string; audio_url: string }

/** ADM-21: one archive of the server. */
export interface Backup {
  name: string;
  size: number;
  at: string;
  uploaded: boolean;
}

/** ADM-21: the backups, and what the scripts said last ("ok|failed <time> <text>"). */
export interface Backups {
  backups: Backup[];
  backup_waiting: boolean;
  restore_waiting: boolean;
  backup_status: string | null;
  restore_status: string | null;
  /** ADM-28: the names root's prune.sh has not deleted yet. */
  deleting: string[];
  /** ADM-29: the admin's choice; null: the server's start value (BACKUP_KEEP_DAYS). */
  retention: Retention | null;
}

/** ADM-29: keep the newest `value` backups, or those of the last `value` days. */
export interface Retention {
  keep: "count" | "days";
  value: number;
}

/** ADM-09 */
export interface AuditRow {
  id: number;
  user_id: number;
  action: string;
  target: string;
  detail: string | null;
  at: string;
}

/** AUTH-16: what the login and account screens must not hard-code. */
export interface AuthSettings {
  dev_login: boolean;
  /** CLI-33 */
  email_login: boolean;
  /** CLI-36 */
  github_login: boolean;
  /** CLI-123: on when the admin set a Google client (`Identity:Google`). */
  google_login?: boolean;
  password_min_length: number;
  name_max_length: number;
  /** AUTH-36: the words that confirm "Delete my account" (`Identity:DeleteConfirmWords`). */
  delete_words?: string[];
  /** CLI-186: how long a return address is kept for a GitHub or Google round trip. */
  next_seconds?: number;
}

export interface Bot {
  id: number;
  username: string;
  name: string;
  /** REL-51: 0 with no icon, higher after each change. */
  icon_version: number;
}

export type ChatBot = Bot & { started: boolean; suspended: boolean; console_url?: string; passkey_required?: boolean };

/** REL-33: is the bot's home computer on? */
export interface BotStatus {
  button_icons_version?: number;
  online: boolean;
  /** REL-33: online, but it answers late. */
  slow: boolean;
  last_seen: string | null;
}

/** REL-14: a bot in the list, with its unread count and status. */
export type ListedBot = Bot & BotStatus & { unread: number; suspended: boolean };

/** REL-18: values the client must not hard-code. */
export interface Settings {
  max_text_length: number;
  max_caption_length: number;
  max_file_size_mb: number;
  sync_page_size: number;
  reconnect_min_seconds: number;
  reconnect_max_seconds: number;
  status_refresh_seconds: number;
  /** REL-51 */
  max_bot_icon_kb: number;
  /** CLI-53 */
  press_wait_seconds: number;
  speech_enabled: boolean;
  speech_pack_mb: number;
  speech_load_seconds: number;
  speech_wait_seconds: number;
  speech_idle_seconds: number;
  speech_file_mb: number;
  speech_file_seconds: number;
  /** REL-57: true when HTML files can open in the app (CLI-90). */
  file_view?: boolean;
}

/** SITE-16: one site of "My apps". */
/** SITE-27: one visitor request, for "Inspect traffic" (CLI-111). */
export interface SiteRequest { id: number; at: string; address: string; method: string; path: string; status: number; ms: number }

/** SITE-45: one page of a site's requests: newer than `after` (live) or older than `before` (the page back), at most `limit`. */
export interface TrafficQuery { after?: number; before?: number; limit: number }
/** SITE-45: the requests oldest first, and whether older ones are kept. */
export interface TrafficPage { requests: SiteRequest[]; older: boolean }

export interface Site {
  id: number;
  name: string;
  url: string;
  online: boolean;
  /** SITE-26: the proxy asks for Dalan's login. */
  login?: boolean;
  /** SITE-29: "off", "dalan" or "passkey" (only the owner). */
  login_mode?: LoginMode;
  /** SITE-62: a console locked to its computer; false for a console set up before the lock. */
  locked?: boolean;
}

/** SITE-48: one record to add in the DNS panel. `name` is as the panel wants it ("www", "@", "_dalan.www"). */
export interface DomainRecord {
  type: "CNAME" | "TXT";
  name: string;
  full_name: string;
  value: string;
}

/** SITE-46, SITE-48: an own domain of a site. `error` is the last check's reason, or null. */
export interface Domain {
  id: number;
  host: string;
  site: string;
  owner_user_id: number;
  state: "waiting" | "active" | "failed";
  error: string | null;
  url: string;
  created_at: string;
  verified_at: string | null;
  last_checked_at: string | null;
  records: DomainRecord[];
}

/** SITE-46: a site's own domains, whether they are on, the limit and the CNAME target. */
export interface SiteDomains {
  enabled: boolean;
  limit: number;
  target: string;
  domains: Domain[];
}

/** SITE-48: the answer of Check: each part on its own. */
export interface DomainCheck {
  domain: Domain;
  txt: boolean;
  points: boolean;
  certificate: boolean;
  txt_error: string | null;
  points_error: string | null;
}

/** AUTH-40: a site with Login with Dalan on; `secret` only right after turn on or New secret. */
export interface LoginClient {
  client_id: string;
  created_at: string;
  secret?: string;
  return_origins: string[];
  /** AUTH-57, AUTH-58, AUTH-61: the client's rules (CLI-190); `max_auth_age` null is the server's value. */
  account_policy?: string;
  method_policy?: string;
  max_auth_age?: number | null;
  phone_allowed?: boolean;
  /** AUTH-73: RS256 or ES256. */
  id_token_alg?: string;
}

/** AUTH-56: a Login with Dalan app that is not a Dalan site, with its rules (AUTH-57, AUTH-58, AUTH-61). `secret` only once. */
export interface OAuthApp {
  client_id: string;
  client_type: "confidential" | "public";
  name: string | null;
  description: string | null;
  redirect_uris: string[];
  post_logout_redirect_uris: string[];
  scopes: string[];
  /** Dalan's own address of the logo (`/oauth/apps/<id>/logo`), or null. */
  logo: string | null;
  created_at: string;
  account_policy: string;
  method_policy: string;
  max_auth_age: number | null;
  phone_allowed: boolean;
  id_token_alg: string;
  secret?: string;
}

/** AUTH-56: what the owner writes for an app; the type only at creation. */
export interface AppDraft {
  name: string;
  description: string;
  redirect_uris: string[];
  post_logout_redirect_uris: string[];
  scopes: string[];
}

/** AUTH-76: one sanitized result for the client owner. */
export interface LoginAttempt {
  at: string;
  step: "authorize" | "token";
  result: string;
  redirect_uri: string | null;
  scopes: string;
  asked: string;
}

export type LoginTest = { claims: Record<string, unknown> } & (
  { result: "ok"; alg: string } | { result: "step"; step: Pick<AuthorizeStep, "reason" | "choices"> }
);

/** AUTH-67: the owner's clients, what this server can send now and its default proof age in seconds. */
export interface LoginClients {
  clients: LoginClient[];
  scopes: string[];
  methods: { sms: boolean; email: boolean };
  fresh_proof_seconds: number;
}

/** AUTH-41: what the consent screen shows. AUTH-61: the phone only when the app may ask for it; its tick starts off. */
export interface Consent {
  client_id: string;
  app_name?: string | null;
  app_description?: string | null;
  app_logo?: string | null;
  url: string;
  name: string;
  username: string | null;
  email: string | null;
  scopes: string[];
  ask_email: boolean;
  phone?: string | null;
  ask_phone?: boolean;
}

/** AUTH-60: one missing step of an app's login: add a contact by code, or prove the account's own one by code. */
export type StepKind = "add_email" | "add_phone" | "prove_email" | "prove_phone";

/** AUTH-60: what the app needs first, why (its account policy, or its login policy), and the account's own contacts. */
export interface AuthorizeStep {
  client_id: string;
  url: string;
  reason: "account" | "method";
  /** One step, or two when either will do. */
  choices: StepKind[];
  email: string | null;
  phone: string | null;
}

/** AUTH-41: the consent question, the address back to the site, or (AUTH-60) a missing step first. */
export type AuthorizeAnswer = { consent: Consent } | { redirect: string } | { step: AuthorizeStep };

/** AUTH-64: the logout question (the app, when known, and who is logged in), the way back, or where the person stands. */
export type LogoutAnswer = { logout: { client_id: string | null; url: string | null; name: string } } | { redirect: string } | { logged_out: boolean };

/** AUTH-43: a site the user allowed. `url` is null when the site is gone. */
export interface AllowedSite {
  client_id: string;
  url: string | null;
  scopes: string[];
  email: boolean;
  created_at: string;
}

/** SITE-16: the sites, the sites domain (empty: sites are off) and the agent's server. */
export interface MySites {
  domain: string;
  scheme: string;
  tunnel_url: string;
  sites: Site[];
}

/** AUTH-21: an access key; the key itself comes only once, from makeKey. */
export interface AccessKey {
  id: number;
  name: string;
  created_at: string;
  expires_at: string;
  /** AUTH-38: the addresses or ranges it may be used from; empty is any. */
  addresses?: string[];
}

/** AUTH-35: a live session of the user. */
export interface AccountSession {
  id: number;
  browser: string;
  system: string;
  /** Null when the server does not know it. */
  address: string | null;
  created_at: string;
  last_used_at: string;
  current: boolean;
}

/** AUTH-44: a browser that skips the second factor. */
export interface TrustedDevice {
  id: number;
  browser: string;
  system: string;
  /** Null when the server does not know it. */
  address: string | null;
  created_at: string;
  expires_at: string;
  current: boolean;
}

export interface Command {
  command: string;
  description: string;
}

/** NTF-12: the query of an inbox page. */
export function inboxQuery(before: number | undefined, unread: boolean): string {
  const query = new URLSearchParams();
  if (before) query.set("before", String(before));
  if (unread) query.set("unread", "true");
  const text = query.toString();
  return text ? `?${text}` : "";
}

const iconPath = (id: number) => `/api/builder/bots/${id}/button-icons`;

const call = createCaller((path, init) => fetch(path, init));

/** REL-52: a file that replies says so in a header. */
const replyHeader = (replyTo?: number): Record<string, string> => replyTo === undefined ? {} : { "X-Reply-To": String(replyTo) };

export const api = {
  me: () => call<User>("GET", "/api/me"),
  authSettings: () => call<AuthSettings>("GET", "/api/auth/settings"),
  devLogin: (phone: string, name: string) => call<LoginAnswer>("POST", "/api/dev/login", { phone, name }),
  /** SEC-06: for a phone or an email. */
  challenge: (target: { phone: string } | { email: string }) =>
    call<{ challenge: string; difficulty: number }>("POST", "/api/auth/challenge", target),
  sendCode: (phone: string, challenge: string, nonce: string) =>
    call<{ expires_in: number; retry_in: number; code_digits: number }>("POST", "/api/auth/sms", { phone, challenge, nonce }),
  /** AUTH-51: a new number also sends the sign-up fields. */
  verifyCode: (phone: string, code: string, name?: string, signup?: SignupFields) =>
    call<LoginAnswer>("POST", "/api/auth/sms/verify", { phone, code, name, ...signup }),
  /** AUTH-24, AUTH-25 */
  sendEmailCode: (email: string, challenge: string, nonce: string) =>
    call<{ expires_in: number; retry_in: number; code_digits: number }>("POST", "/api/auth/email", { email, challenge, nonce }),
  verifyEmailCode: (email: string, code: string, name?: string, signup?: SignupFields) =>
    call<LoginAnswer>("POST", "/api/auth/email/verify", { email, code, name, ...signup }),
  /** AUTH-26: the code comes from sendCode. */
  addPhone: (phone: string, code: string, noMerge = false) =>
    call<User>("POST", "/api/account/phone", { phone, code, ...(noMerge ? { no_merge: true } : {}) }),
  /** AUTH-52: keeps the number unproven, with no SMS. */
  keepPhone: (phone: string) => call<User>("POST", "/api/account/phone", { phone }),
  /** AUTH-30: the code comes from sendEmailCode. */
  addEmail: (email: string, code: string, noMerge = false) =>
    call<User>("POST", "/api/account/email", { email, code, ...(noMerge ? { no_merge: true } : {}) }),
  /** AUTH-60: a code sent to the account's own email or phone proves it in this session (step-up). */
  proveContact: (kind: "email" | "phone", code: string) => call<null>("POST", "/api/account/proof", { kind, code }),
  /** AUTH-49: keeps the address unproven and sends one link to it. */
  sendEmailLink: (email: string) => call<User>("POST", "/api/account/email", { email }),
  proveEmailLink: (token: string) => call<User>("POST", "/api/auth/email/link", { token }),
  /** NTF-16, CLI-160: the link of a security alert ends every session of its user. */
  revokeSessions: (token: string) => call<{ ended: number }>("POST", "/api/auth/revoke", { token }),
  /** AUTH-47 */
  saveProfile: (profile: { first_name: string; last_name: string; national_id: string }) =>
    call<User>("PUT", "/api/account/profile", profile),
  /** AUTH-31 */
  mergePlan: () => call<MergePlan>("GET", "/api/account/merge"),
  /** AUTH-34: the answer is the kept account. SEC-15: `code` is the admin's TOTP or recovery code. */
  merge: (code?: string) => call<User>("POST", "/api/account/merge", code ? { code } : undefined),
  dropMerge: () => call<null>("DELETE", "/api/account/merge"),
  passwordLogin: (login: string, password: string) => call<LoginAnswer>("POST", "/api/auth/password", { login, password }),
  /** AUTH-37: the second step of a login that answered `totp_required`; `code` is a TOTP or a recovery code. */
  /** AUTH-44: `trust` makes this browser skip the code next time. */
  totpLogin: (ticket: string, code: string, trust: boolean) => call<User>("POST", "/api/auth/totp", { ticket, code, trust }),
  trustedDevices: async () => (await call<{ devices: TrustedDevice[] }>("GET", "/api/account/trusted-devices")).devices,
  forgetTrustedDevice: (id: number) => call<null>("DELETE", `/api/account/trusted-devices/${encodeURIComponent(String(id))}`),
  forgetTrustedDevices: () => call<null>("DELETE", "/api/account/trusted-devices"),
  /** AUTH-37: starts the set-up: the secret, its otpauth address and its QR (SVG). */
  totpStart: () => call<{ secret: string; otpauth_url: string; qr_svg: string }>("POST", "/api/account/totp"),
  totpConfirm: (code: string) => call<{ recovery_codes: string[] }>("POST", "/api/account/totp/confirm", { code }),
  totpOff: (code: string) => call<null>("POST", "/api/account/totp/off", { code }),
  setPassword: (password: string, current?: string) =>
    call<null>("POST", "/api/account/password", { password, current_password: current }),
  setUsername: (username: string) => call<User>("POST", "/api/account/username", { username }),
  logout: () => call<null>("POST", "/api/logout"),
  /** AUTH-35 */
  sessions: async () => (await call<{ sessions: AccountSession[] }>("GET", "/api/account/sessions")).sessions,
  endSession: (id: string | number) => call<null>("DELETE", `/api/account/sessions/${encodeURIComponent(String(id))}`),
  endOtherSessions: () => call<null>("DELETE", "/api/account/sessions"),
  /** AUTH-36: the code goes to the account's own phone, else its email (`channel`). */
  deleteChallenge: () => call<{ challenge: string; difficulty: number; channel: "sms" | "email" }>("POST", "/api/account/delete/challenge"),
  deleteCode: (challenge: string, nonce: string) => call<null>("POST", "/api/account/delete/code", { challenge, nonce }),
  deleteAccount: (proof: { word: string; password?: string; code?: string }) => call<null>("POST", "/api/account/delete", proof),
  settings: () => call<Settings>("GET", "/api/settings"),
  bots: async () => (await call<{ bots: ListedBot[] }>("GET", "/api/bots")).bots,
  /** REL-70: a locked bot answers only `passkey_required` with its name and icon, until a passkey check in this browser. */
  findBot: (username: string) =>
    call<ChatBot>("GET", `/api/bots/by-username/${encodeURIComponent(username)}`),
  /** REL-72: the address of a passkey check on the owner's console site. */
  botPasskeyCheck: (botId: number, purpose: "chat" | "settings") =>
    call<{ url: string }>("POST", `/api/bots/${botId}/passkey/check`, { for: purpose }),
  /** REL-70: the code of a check opens the owner's locked bots in this browser. */
  unlockBot: (botId: number, code: string) => call<{ unlocked: boolean }>("POST", `/api/bots/${botId}/passkey/unlock`, { code }),
  /** REL-69, REL-71: on with a check's code; off with a code or a recovery code. */
  setBotPasskey: (botId: number, body: { on: boolean; code?: string; recovery_code?: string }) =>
    call<{ bot: BuilderBot; recovery_codes?: string[] }>("PUT", `/api/bots/${botId}/passkey`, body),
  /** REL-15; `replyTo` (REL-52) is the message it replies to. */
  send: (botId: number, text: string, replyTo?: number) =>
    call<Message>("POST", `/api/bots/${botId}/messages`, replyTo === undefined ? { text } : { text, reply_to: replyTo }),
  messages: (botId: number, range: { after?: number; before?: number }) => {
    const query = new URLSearchParams(Object.entries(range).map(([name, value]) => [name, String(value)]));
    return call<Page>("GET", `/api/bots/${botId}/messages?${query}`);
  },
  /** REL-74: deletes one message for the user and the bot; the answer is its stub, for `chats.receive`. */
  deleteMessage: (botId: number, messageId: number) => call<Message>("DELETE", `/api/bots/${botId}/messages/${messageId}`),
  /** REL-75: removes every message up to this id; the chat stays. The answer goes to `chats.receive`. */
  clearMessages: (botId: number, upTo: number) => call<Message | Cleared>("DELETE", `/api/bots/${botId}/messages?up_to=${upTo}`),
  /** REL-28: the file is the body; its name and the caption go percent-encoded in headers. */
  sendFile: (botId: number, file: File, caption: string, replyTo?: number) => call<Message>("POST", `/api/bots/${botId}/files`, file,
    { "X-File-Name": encodeURIComponent(file.name), "X-Caption": encodeURIComponent(caption), ...replyHeader(replyTo) }),
  /** REL-51 */
  ownerIcons: (id: number) => call<OwnerIcons>("GET", iconPath(id)),
  uploadButtonIcon: (id: number, name: string, file: File, tint: boolean, replace: boolean) =>
    call<OwnerIcon>("PUT", `${iconPath(id)}/${encodeURIComponent(name)}?tint=${tint}${replace ? "&replace=true" : ""}`, file),
  editButtonIcon: (id: number, name: string, patch: { name?: string; tint?: boolean }) =>
    call<OwnerIcon>("PATCH", `${iconPath(id)}/${encodeURIComponent(name)}`, patch),
  deleteButtonIcon: (id: number, name: string) => call<unknown>("DELETE", `${iconPath(id)}/${encodeURIComponent(name)}`),
  setBotIcon: (botId: number, image: Blob) => call<unknown>("PUT", `/api/builder/bots/${botId}/icon`, image),
  removeBotIcon: (botId: number) => call<unknown>("DELETE", `/api/builder/bots/${botId}/icon`),
  /** REL-29: where the browser loads a file of the chat. */
  fileUrl: (botId: number, fileId: string) => `/api/bots/${botId}/files/${encodeURIComponent(fileId)}`,
  /** REL-57: a short-lived link to an HTML file on the view host (CLI-90). */
  fileViewLink: (botId: number, fileId: string) =>
    call<{ url: string; expires_at: string }>("POST", `/api/bots/${botId}/files/${encodeURIComponent(fileId)}/view`),
  press: (botId: number, messageId: number, data: string) =>
    call<{ id: string }>("POST", `/api/bots/${botId}/callbacks`, { message_id: messageId, data }),
  /** REL-32: the user read the chat up to this message. */
  read: (botId: number, messageId: number) => call<{ unread: number }>("POST", `/api/bots/${botId}/read`, { message_id: messageId }),
  buttonIcons: (id: number) => call<{ version: number; icons: ButtonIcon[] }>("GET", `/api/bots/${id}/button-icons`),
  status: (botId: number) => call<BotStatus>("GET", `/api/bots/${botId}/status`),
  // REL-58: takes the chat off the user's list; the next message starts it again.
  deleteChat: (botId: number) => call<{ deleted: boolean }>("DELETE", `/api/bots/${botId}/chat`),
  /** REL-35: the server's push key, or null when push is off. */
  pushKey: async () => (await call<{ key: string | null }>("GET", "/api/push")).key,
  subscribe: (subscription: PushSubscriptionJSON) => call<null>("POST", "/api/push/subscribe", subscription),
  unsubscribe: (endpoint: string) => call<null>("POST", "/api/push/unsubscribe", { endpoint }),
  builderBots: async () => (await call<{ bots: BuilderBot[] }>("GET", "/api/builder/bots")).bots,
  createBot: (username: string, name: string) => call<NewToken>("POST", "/api/builder/bots", { username, name }),
  mySites: () => call<MySites>("GET", "/api/sites"),
  /** SITE-53: which of these names this user could take, in the order asked. */
  freeSiteNames: async (names: string[]) => (await call<{ free: string[] }>("GET", `/api/sites/free?names=${encodeURIComponent(names.join(","))}`)).free,
  /** NTF-12: `before` is the oldest id shown; `unread` lists only the unread ones (the bell, CLI-96). */
  inbox: (before?: number, unread = false) => call<InboxPage>("GET", `/api/inbox${inboxQuery(before, unread)}`),
  readInbox: (upTo: number) => call<null>("POST", "/api/inbox/read", { up_to: upTo }),
  /** NTF-12: marks these notices read, or unread with `read` false. */
  markNotices: (ids: number[], read: boolean) => call<null>("POST", "/api/inbox/read", { ids, read }),
  deleteNotice: (id: number) => call<null>("DELETE", `/api/inbox/${id}`),
  /** NTF-12: clears the inbox up to the newest id shown. */
  clearInbox: (upTo: number) => call<null>("DELETE", `/api/inbox?up_to=${upTo}`),
  deleteSite: (siteId: number) => call<null>("DELETE", `/api/sites/${siteId}`),
  reserveSite: (name: string) => call<Site>("POST", "/api/sites", { name }),
  /** SITE-27: the site's last requests after the id `after`, oldest first. */
  siteRequests: (siteId: number, query: TrafficQuery) => call<TrafficPage>("GET", `/api/sites/${siteId}/requests?${
    new URLSearchParams(Object.entries(query).filter(([, value]) => value !== undefined).map(([name, value]) => [name, String(value)]))}`),
  /** SITE-46 to SITE-48: a site's own domains. */
  siteDomains: (siteId: number) => call<SiteDomains>("GET", `/api/sites/${siteId}/domains`),
  addDomain: (siteId: number, host: string) => call<Domain>("POST", `/api/sites/${siteId}/domains`, { host }),
  checkDomain: (siteId: number, domainId: number) => call<DomainCheck>("POST", `/api/sites/${siteId}/domains/${domainId}/check`),
  removeDomain: (siteId: number, domainId: number) => call<null>("DELETE", `/api/sites/${siteId}/domains/${domainId}`),
  /** ADM-33 */
  adminDomains: async () => (await call<{ domains: Domain[] }>("GET", "/api/admin/domains")).domains,
  adminRemoveDomain: (domainId: number) => call<null>("DELETE", `/api/admin/domains/${domainId}`),
  /** SITE-26 */
  setProxyLogin: (siteId: number, on: boolean) => call<Site>("PUT", `/api/sites/${siteId}/login`, { on }),
  /** SITE-29: "off", "dalan" or "passkey" (CLI-139). */
  setLoginMode: (siteId: number, mode: LoginMode) => call<Site>("PUT", `/api/sites/${siteId}/login`, { mode }),
  /** SITE-31, CLI-142: a one-time link to add a passkey on the site; `url` holds the secret after "#". */
  /** AUTH-40 */
  loginClients: () => call<LoginClients>("GET", "/api/oauth/clients"),
  recentSignIns: async (id: string) =>
    (await call<{ sign_ins: LoginAttempt[] }>("GET", `/api/oauth/clients/${encodeURIComponent(id)}/sign-ins`)).sign_ins,
  testLogin: (id: string, email: boolean, phone: boolean) =>
    call<LoginTest>("POST", `/api/oauth/clients/${encodeURIComponent(id)}/test?email=${email}&phone=${phone}`),
  turnOnLogin: (site: string) => call<LoginClient>("POST", "/api/oauth/clients", { site }),
  newLoginSecret: (site: string) => call<LoginClient>("POST", `/api/oauth/clients/${encodeURIComponent(site)}/secret`),
  turnOffLogin: (site: string) => call<null>("DELETE", `/api/oauth/clients/${encodeURIComponent(site)}`),
  /** CLI-190: validation precedes the single write of all four fields. */
  setLoginRules: (site: string, rules: PolicyValues) =>
    call<LoginClient>("PUT", `/api/oauth/clients/${encodeURIComponent(site)}/rules`, {
      account_policy: rules.account, method_policy: rules.method, max_auth_age: rules.maxAge, phone_allowed: rules.phone,
      id_token_alg: rules.alg,
    }),
  /** AUTH-56: the owner's Login with Dalan apps; their rules use setLoginRules with the app's id. */
  loginApps: async () => (await call<{ apps: OAuthApp[] }>("GET", "/api/oauth/apps")).apps,
  loginApp: (clientId: string) => call<OAuthApp>("GET", `/api/oauth/apps/${encodeURIComponent(clientId)}`),
  createLoginApp: (type: OAuthApp["client_type"], draft: AppDraft) => call<OAuthApp>("POST", "/api/oauth/apps", { client_type: type, ...draft }),
  editLoginApp: (clientId: string, draft: AppDraft) => call<OAuthApp>("PUT", `/api/oauth/apps/${encodeURIComponent(clientId)}`, draft),
  newLoginAppSecret: (clientId: string) => call<OAuthApp>("POST", `/api/oauth/apps/${encodeURIComponent(clientId)}/secret`),
  setLoginAppLogo: (clientId: string, image: Blob) => call<OAuthApp>("PUT", `/api/oauth/apps/${encodeURIComponent(clientId)}/logo`, image),
  removeLoginAppLogo: (clientId: string) => call<OAuthApp>("DELETE", `/api/oauth/apps/${encodeURIComponent(clientId)}/logo`),
  deleteLoginApp: (clientId: string) => call<null>("DELETE", `/api/oauth/apps/${encodeURIComponent(clientId)}`),
  /** AUTH-41: `query` is the query of /oauth/authorize as the site sent it; answer null only asks. */
  authorize: (query: string, answer: "allow" | "deny" | null, email: boolean, phone = false) =>
    call<AuthorizeAnswer>("POST", "/oauth/authorize", { query, answer, email, phone }),
  /** AUTH-64: `query` is the query of /oauth/logout as the app sent it; answer null only asks. */
  oauthLogout: (query: string, answer: "yes" | "no" | null) => call<LogoutAnswer>("POST", "/oauth/logout", { query, answer }),
  /** AUTH-43 */
  allowedSites: async () => (await call<{ sites: AllowedSite[] }>("GET", "/api/account/allowed-sites")).sites,
  removeAllowedSite: (clientId: string) => call<null>("DELETE", `/api/account/allowed-sites/${encodeURIComponent(clientId)}`),
  accessKeys: async () => (await call<{ keys: AccessKey[] }>("GET", "/api/account/keys")).keys,
  makeKey: (name: string) => call<AccessKey & { key: string }>("POST", "/api/account/keys", { name }),
  deleteKey: (keyId: number) => call<null>("DELETE", `/api/account/keys/${keyId}`),
  /** AUTH-38: an empty list lets the key work from any address. */
  setKeyAddresses: (keyId: number, addresses: string[]) => call<unknown>("PUT", `/api/account/keys/${keyId}/addresses`, { addresses }),
  rotateToken: (botId: number) => call<NewToken>("POST", `/api/builder/bots/${botId}/token`),
  renameBot: (botId: number, name: string) => call<BuilderBot>("PATCH", `/api/builder/bots/${botId}`, { name }),
  deleteBot: (botId: number) => call<{ id: number; deleted: boolean }>("DELETE", `/api/builder/bots/${botId}`),
  /** CLI-82 */
  adminOverview: () => call<AdminOverview>("GET", "/api/admin/overview"),
  /** ADM-30 */
  adminAgentUpdates: () => call<{ versions: AgentUpdate[] }>("GET", "/api/admin/agent-updates"),
  /** ADM-31 */
  /** ADM-32 */
  makeAgentVersionPublic: (version: string) => call<{ version: string }>("POST", `/api/admin/agent-updates/${encodeURIComponent(version)}/public`),
  /** ADM-32, CLI-159 */
  agentChannel: () => call<{ beta: boolean }>("GET", "/api/sites/agent-channel"),
  setAgentChannel: (beta: boolean) => call<{ beta: boolean }>("PUT", "/api/sites/agent-channel", { beta }),
  resumeAgentVersion: (version: string) => call<{ version: string }>("POST", `/api/admin/agent-updates/${encodeURIComponent(version)}/resume`),
  /** ADM-25: the last `days` days, today last. */
  adminStats: (days: number) => call<SiteStats>("GET", `/api/admin/stats?days=${days}`),
  /** ADM-26, ADM-27: with a step, also the users stuck there. */
  adminFunnel: (days: number, step?: FunnelStep) =>
    call<Funnel>("GET", `/api/admin/funnel?days=${days}${step ? `&step=${step}` : ""}`),
  adminSettings: async () => (await call<{ settings: Setting[] }>("GET", "/api/admin/settings")).settings,
  setSetting: (key: string, value: string) => call<Setting>("PUT", `/api/admin/settings/${encodeURIComponent(key)}`, { value }),
  resetSetting: (key: string) => call<Setting>("DELETE", `/api/admin/settings/${encodeURIComponent(key)}`),
  /** ADM-11: with no search, everyone, newest first; `before` is the last id of the page shown. */
  adminUsers: async (query: string, before?: number) =>
    (await call<{ users: AdminUser[] }>("GET", `/api/admin/users?${adminListQuery(query, before)}`)).users,
  builderRequests: async () => (await call<{ users: AdminUser[] }>("GET", "/api/admin/users?builder=requested")).users,
  /** ADM-20 */
  adminUser: (userId: number) => call<{ user: AdminUser; bots: AdminBot[] }>("GET", `/api/admin/users/${userId}`),
  adminBot: (botId: number) => call<{ bot: AdminBot; owner: AdminUser | null }>("GET", `/api/admin/bots/${botId}`),
  setBuilder: (userId: number, approve: boolean) => call<AdminUser>("POST", `/api/admin/users/${userId}/builder`, { approve }),
  suspendUser: (userId: number, suspended: boolean) => call<AdminUser>("POST", `/api/admin/users/${userId}/suspend`, { suspended }),
  adminBots: async (query: string, before?: number) =>
    (await call<{ bots: AdminBot[] }>("GET", `/api/admin/bots?${adminListQuery(query, before)}`)).bots,
  suspendBot: (botId: number, suspended: boolean) => call<AdminBot>("POST", `/api/admin/bots/${botId}/suspend`, { suspended }),
  accessLog: async (filter: string, value: string, before?: number) => {
    const query = new URLSearchParams({ [filter]: value, ...(before ? { before: String(before) } : {}) });
    return (await call<{ rows: AccessRow[] }>("GET", `/api/admin/access-log?${query}`)).rows;
  },
  audit: async (before?: number) =>
    (await call<{ rows: AuditRow[] }>("GET", `/api/admin/audit${before ? `?before=${before}` : ""}`)).rows,
  /** ADM-14 */
  /** CLI-72: the live version and commit. */
  publicSettings: () => call<PublicNumbers>("GET", "/api/public/settings"),
  /** ADM-17 */
  contact: (email: string, subject: string, text: string, challenge_id?: string, challenge_answer?: string) =>
    call<{ id: number; pending: boolean }>("POST", "/api/contact", { email, subject, text, challenge_id, challenge_answer }),
  supportChallenge: () => call<SupportChallenge>("POST", "/api/support/challenge", {}),
  verifySupport: (token: string) => call<{ id: number }>("POST", "/api/support/guest/verify", { token }),
  resendSupport: (id: number, email: string, challenge_id: string, challenge_answer: string) =>
    call<unknown>("POST", "/api/support/guest/resend", { id, email, challenge_id, challenge_answer }),
  supportList: async (admin = false, before?: number) =>
    (await call<{ rows: SupportTopic[] }>("GET", `/api/${admin ? "admin/" : ""}support${before ? `?before=${before}` : ""}`)).rows,
  supportHistory: (id: number, admin: boolean, guest: boolean, before?: number) =>
    call<SupportHistory>("GET", `/api/${admin ? "admin/" : ""}support/${guest ? "guest/" : ""}${id}${before ? `?before=${before}` : ""}`),
  supportReply: (id: number, admin: boolean, guest: boolean, text: string, request_id: string) =>
    call<SupportMessage>("POST", `/api/${admin ? "admin/" : ""}support/${guest ? "guest/" : ""}${id}/replies`, { text, request_id }),
  supportResolve: (id: number, resolved: boolean) => call<{ resolved: boolean }>("POST", `/api/admin/support/${id}/status`, { resolved }),
  markMessage: (id: number, read: boolean) => call<ContactMessage>("POST", `/api/admin/contact/${id}/read`, { read }),
  /** REL-43 */
  showcase: (category: string, after?: number) => {
    const query = new URLSearchParams({ ...(category ? { category } : {}), ...(after ? { after: String(after) } : {}) });
    return call<{ categories: string[]; bots: ShowcaseBot[] }>("GET", `/api/showcase?${query}`);
  },
  /** REL-40 to REL-42 */
  askShowcase: (botId: number, description: string, category: string) =>
    call<BuilderBot["showcase"]>("PUT", `/api/builder/bots/${botId}/showcase`, { description, category }),
  ownIconUrl: (botId: number) => `/api/builder/bots/${botId}/showcase/icon`,
  leaveShowcase: (botId: number) => call<null>("DELETE", `/api/builder/bots/${botId}/showcase`),
  /** REL-65: null unlinks. */
  setBotSite: (botId: number, site: string | null) => call<BuilderBot>("PUT", `/api/builder/bots/${botId}/site`, { site }),
  /** REL-64 */
  setBotPrivate: (botId: number, isPrivate: boolean, proof: { code?: string; recovery_code?: string } = {}) =>
    call<BuilderBot>("PUT", `/api/builder/bots/${botId}/visibility`, { private: isPrivate, ...proof }),
  /** ADM-13 */
  backups: () => call<Backups>("GET", "/api/admin/backups"),
  startBackup: () => call<null>("POST", "/api/admin/backups"),
  backupUrl: (name: string) => `/api/admin/backups/${encodeURIComponent(name)}`,
  uploadBackup: (file: Blob) => call<Backup>("POST", "/api/admin/backups/upload", file),
  restoreBackup: (name: string, confirm: string) => call<null>("POST", `/api/admin/backups/${encodeURIComponent(name)}/restore`, { confirm }),
  deleteBackup: (name: string) => call<null>("DELETE", `/api/admin/backups/${encodeURIComponent(name)}`),
  saveRetention: (retention: Retention) => call<null>("PUT", "/api/admin/backups/retention", retention),
  showcaseRequests: async () => (await call<{ entries: ShowcaseRequest[] }>("GET", "/api/admin/showcase")).entries,
  reviewShowcase: (botId: number, approve: boolean) => call<null>("POST", `/api/admin/showcase/${botId}`, { approve }),
  /** ADM-37, ADM-39, ADM-40 */
  showcaseListed: () => call<ShowcaseList>("GET", "/api/admin/showcase/listed"),
  addShowcaseItem: (item: ShowcaseDraft) => call<ShowcaseList>("POST", "/api/admin/showcase/entries", item),
  changeShowcaseItem: (id: number, item: ShowcaseDraft) => call<ShowcaseList>("PUT", `/api/admin/showcase/entries/${id}`, item),
  deleteShowcaseItem: (id: number) => call<ShowcaseList>("DELETE", `/api/admin/showcase/entries/${id}`),
  moveShowcase: (what: "entries" | "bots", id: number, up: boolean) => call<ShowcaseList>("POST", `/api/admin/showcase/${what}/${id}/move`, { up }),
  /** ADM-42 */
  setBotPictures: (id: number, change: { pictures: PicturesChange | null; alt_fa: string; alt_en: string }) =>
    call<ShowcaseList>("PUT", `/api/admin/showcase/bots/${id}/pictures`, change),
  addShowcaseBot: (bot_id: number, description: string, category: string) =>
    call<ShowcaseList>("POST", "/api/admin/showcase/bots", { bot_id, description, category }),
  commands: async (botId: number) =>
    (await call<{ commands: Command[] }>("GET", `/api/bots/${botId}/commands`)).commands,
};
