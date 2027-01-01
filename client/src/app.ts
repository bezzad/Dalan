// What every screen can use.
import { ApiError, type AuthSettings, type ChatBot, type User } from "./api.ts";
import type { Language, TextKey } from "./i18n.ts";
import type { Chats, Message } from "./messages.ts";
import type { Theme } from "./theme.ts";

export interface App {
  language: Language;
  theme: Theme;
  user: User;
  auth: AuthSettings;
  chats: Chats;
  buttonIcons: import("./buttonIcons.ts").ButtonIcons;
  /** CLI-235: the drawings of the SVGs in messages. */
  svgIcons: import("./svgIcons.ts").SvgIcons;
  openedBots: Map<string, ChatBot>;
  maxTextLength: number;
  maxFileSizeMb: number;
  speech?: import("./speech-file.ts").FileLimits;
  /** CLI-90: HTML files open in the app; false shows only Download. */
  fileView: boolean;
  /** CLI-19: how often an open chat asks for the bot's status. */
  statusRefreshSeconds: number;
  /** REL-51: the size limit of a bot icon. */
  maxBotIconKb: number;
  /** CLI-53: how long a pressed button waits for the bot. */
  pressWaitSeconds: number;
  /** CLI-51: goes to the screen of an address ("/chats", "/bots/new", "/@name") without a page load. */
  go(path: string): void;
  /** CLI-77: draws the open screen again (the language or the theme changed). */
  refresh(): void;
  logout(): void;
}

/** LIVE-09: the data of an "answer" event. */
export interface PressAnswer {
  callback_id: string;
  text?: string;
  show_alert: boolean;
}

/** What the open screen does with live events. */
export interface Screen {
  element: HTMLElement;
  dispose?(reason: "navigate" | "logout"): void;
  /** A redraw when a message of this chat arrived or changed; `message` is missing after a sync. */
  onMessage?(botId: number, message?: Message): void;
  /** CLI-13 and CLI-53: the bot answered a press, maybe with a text. */
  onAnswer?(botId: number, answer: PressAnswer): void;
  /** LIVE-10: the user read a chat on some device. */
  onRead?(botId: number): void;
  /** LIVE-11 and CLI-151: the bot is doing something ("typing"). */
  onAction?(botId: number, action: string, seconds: number): void;
}

/** The text to show for a failed call. */
/** CLI-36: the error the GitHub login sent back in the address ("?login_error=..."), or null. */
export function loginErrorText(search: string): TextKey | null {
  const code = new URLSearchParams(search).get("login_error");
  return code ? errorText(new ApiError(0, code)) : null;
}

export function errorText(error: unknown): TextKey {
  if (!(error instanceof ApiError)) return "failed";
  switch (error.code) {
    case "bot_not_found": return "botNotFound";
    // CLI-190, AUTH-67
    case "method_unavailable": return "methUnavailable";
    case "invalid_account_policy":
    case "invalid_method_policy": return "unknownRule";
    case "invalid_max_auth_age": return "maxAgeBad";
    // CLI-190 part 2, AUTH-56
    case "invalid_name": return "appNameBad";
    case "invalid_description": return "appDescriptionBad";
    case "invalid_redirect_uri":
    case "invalid_post_logout_redirect_uri": return "appAddressBad";
    case "invalid_scope": return "appScopeBad";
    case "invalid_client_type":
    case "client_type_fixed": return "appKindHelp";
    case "too_many_apps": return "tooManyApps";
    case "logo_too_big": return "logoTooBig";
    case "invalid_logo": return "logoBad";
    case "public_client": return "kindPublicNoSecret";
    case "app_not_found": return "appMissing";
    // REL-69 to REL-72
    case "passkey_required": return "passkeyBadCode";
    case "no_passkey_site": return "passkeyNoSite";
    case "text_too_long": return "textTooLong";
    case "file_too_big": return "fileTooBig";
    case "upload_limit": return "uploadLimit";
    case "button_not_found": return "buttonGone";
    case "rate_limited": return "tooFast";
    case "bad_request": return "badPhone";
    case "bad_phone": return "badPhone";
    case "wrong_code": return "wrongCode";
    case "sms_wait": return "smsWait";
    case "sms_limit": return "smsLimit";
    case "sms_unavailable": return "smsUnavailable";
    case "bad_email": return "badEmail";
    case "bad_text": return "badContactText";
    case "too_many_messages": return "tooManyMessages";
    case "email_wait": return "emailWait";
    case "email_limit": return "emailLimit";
    case "email_unavailable": return "emailUnavailable";
    case "phone_required": return "phoneRequired";
    case "national_id_required": return "nationalIdRequired";
    case "national_id_mismatch": return "nationalIdMismatch";
    case "national_id_unknown": return "nationalIdUnknown";
    case "bad_national_id": return "badNationalId";
    case "bad_person_name": return "badPersonName";
    case "bad_link": return "badLink";
    case "signup_required": return "signupNote";
    case "log_in_to_merge": return "logInToMerge";
    case "email_failed": return "emailFailed";
    case "phone_taken": return "phoneTaken";
    case "has_phone": return "hasPhone";
    case "has_email": return "hasEmail";
    case "has_github": return "hasGithub";
    case "owns_things": return "ownsThings";
    case "bad_word": return "badDeleteWord";
    case "bad_proof": return "badDeleteProof";
    case "admin_delete": return "adminDelete";
    case "bad_address": return "badAddress";
    // ADM-38
    case "bad_site_address": return "showcaseAddressBad";
    case "bad_picture": return "showcasePictureBad";
    case "bad_showcase_text": return "showcaseTextBad";
    case "showcase_exists": return "showcaseExists";
    case "too_many_addresses": return "tooManyAddresses";
    case "key_address_refused": return "keyAddressRefused";
    case "merge_needed": return "mergeNeeded";
    case "no_merge": return "noMerge";
    case "wrong_login": return "wrongLogin";
    case "weak_password": return "weakPassword";
    case "wrong_password": return "wrongPassword";
    case "bad_username": return "badUsername";
    case "username_taken": return "usernameTaken";
    case "bot_suspended": return "botSuspended";
    case "suspended": return "accountSuspended";
    case "github_state": return "githubState";
    case "github_denied": return "githubDenied";
    case "github_no_email": return "githubNoEmail";
    case "github_unavailable": return "githubUnavailable";
    case "google_state": return "googleState";
    case "google_denied": return "googleDenied";
    case "google_no_email": return "googleNoEmail";
    case "google_unavailable": return "googleUnavailable";
    case "not_builder": return "notBuilder";
    case "bot_limit": return "botLimit";
    case "name_taken": return "nameTaken";
    case "bad_name": return "badSiteName";
    case "site_limit": return "siteLimit";
    case "sites_off": return "sitesOff";
    // SITE-46 to SITE-48 (CLI-157).
    case "bad_domain": return "badDomain";
    case "dalan_domain": return "dalanDomain";
    case "domain_taken": return "domainTaken";
    case "domain_limit": return "domainLimit";
    case "domains_off": return "domainsOff";
    case "too_many_checks": return "tooManyChecks";
    case "domain_not_found": return "domainNotFound";
    case "bad_value": return "badValue";
    case "bad_icon": return "badIcon";
    case "showcase_not_found": return "showcaseFirst";
    // AUTH-37, SEC-15, ADM-19 (m29).
    case "admin_merge": return "adminMerge";
    case "admin_needs_2fa": return "adminNeeds2fa";
    case "totp_on": return "totpOn";
    case "totp_not_allowed": return "totpNotAllowed";
    case "out_of_range": return "outOfRange";
    // ADM-21 (m69): the backup folder or the new dalan.service is missing on the server.
    case "backup_not_ready": return "backupNotReady";
    // CLI-130: the server answered, so it is not the connection.
    default: return error.status === 0 ? "failed" : "serverFailed";
  }
}
