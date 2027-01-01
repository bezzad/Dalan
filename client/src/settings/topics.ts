// CLI-83: the topics of the admin settings page, by what the admin wants to do. Every described setting (settings.json of
// Dalan.Admin, ADM-19) is here exactly once, the most used first; client/tests/adminSettings.test.ts fails for one that is not.
// Pure, so tests run without a browser.
import type { GlyphName } from "../icon.ts";
import type { Lang } from "../i18n.ts";
import type { Setting } from "../panels.ts";

type Text = Record<Lang, string>;

export interface SettingGroup {
  title: Text;
  keys: readonly string[];
}

export interface SettingTopic {
  /** The last part of its address: /dashboard/admin/settings/<id>. */
  id: string;
  glyph: GlyphName;
  name: Text;
  help: Text;
  groups: readonly SettingGroup[];
  /** The rare technical ones: folded at the end of the page. */
  advanced: readonly string[];
}

export const settingTopics: readonly SettingTopic[] = [
  {
    id: "login", glyph: "shield",
    name: { fa: "ورود و امنیت", en: "Login and security" },
    help: { fa: "رمز عبور، ماندن در حساب و ورود دومرحله‌ای", en: "Passwords, staying logged in and the second factor" },
    groups: [
      { title: { fa: "رمز عبور", en: "Password" }, keys: ["Identity:PasswordMinLength", "Identity:PasswordTries", "Identity:PasswordTriesWindowMinutes"] },
      { title: { fa: "ماندن در حساب", en: "Staying logged in" }, keys: ["Identity:RefreshTokenDays", "Identity:KnownDevicesPerUser", "Identity:RevokeLinkHours"] },
      { title: { fa: "ورود دومرحله‌ای", en: "Second factor" }, keys: ["Identity:TrustedDeviceDays", "Identity:TotpMaxTries", "Identity:TotpTicketMinutes", "Identity:RecoveryCodes"] },
    ],
    advanced: [
      "Identity:PasswordMaxLength", "Identity:PasswordTriesPerIp", "Identity:PasswordIterations", "Identity:PasswordMemoryKb", "Identity:PasswordHashConcurrency",
      "Identity:PowDifficultyBits", "Identity:PowChallengeSeconds", "Identity:TotpStepSeconds", "Identity:TotpWindowSteps",
      "Identity:AccessTokenMinutes", "Identity:RefreshReuseGraceSeconds",
      "Identity:GitHub:StateSeconds", "Identity:GitHub:TimeoutSeconds", "Identity:GitHub:Tries",
      "Identity:Google:StateSeconds", "Identity:Google:TimeoutSeconds", "Identity:Google:Tries",
    ],
  },
  {
    id: "accounts", glyph: "users",
    name: { fa: "کاربران و حساب‌ها", en: "Users and accounts" },
    help: { fa: "ثبت‌نام، حذف و ادغام حساب، و کلید دسترسی", en: "Sign-up, deleting and merging accounts, and access keys" },
    groups: [
      { title: { fa: "ثبت‌نام", en: "Sign-up" }, keys: ["Identity:AutoBuilder", "Identity:SignupFields", "Identity:NationalIdCheck", "Identity:MaxNameLength", "Identity:MaxPersonNameLength"] },
      { title: { fa: "حذف و ادغام حساب", en: "Deleting and merging" }, keys: ["Identity:DeleteConfirmWords", "Identity:MergeSeconds"] },
      { title: { fa: "کلید دسترسی", en: "Access keys" }, keys: ["Identity:MaxAccessKeys", "Identity:AccessKeyDays", "Identity:MaxKeyAddresses"] },
    ],
    advanced: ["Identity:MergeRetrySeconds"],
  },
  {
    id: "sms-email", glyph: "mail",
    name: { fa: "پیامک و ایمیل", en: "SMS and email" },
    help: { fa: "کدهای ورود، سقف ارسال و سرویس پیامک", en: "Login codes, sending limits and the SMS service" },
    groups: [
      { title: { fa: "کد پیامک", en: "SMS code" }, keys: ["Identity:SmsCodeDigits", "Identity:SmsCodeSeconds", "Identity:SmsCodeTries", "Identity:SmsWaitSeconds", "Identity:SmsLongWaitSeconds"] },
      { title: { fa: "سقف ارسال پیامک", en: "SMS limits" }, keys: ["Identity:SmsPerPhonePerDay", "Identity:SmsPerIpPerDay", "Identity:SmsPerDay"] },
      { title: { fa: "کد ایمیل", en: "Email code" }, keys: ["Identity:EmailCodeDigits", "Identity:EmailCodeSeconds", "Identity:EmailCodeTries", "Identity:EmailWaitSeconds", "Identity:EmailLongWaitSeconds", "Identity:EmailLinkHours"] },
      { title: { fa: "سقف ارسال ایمیل", en: "Email limits" }, keys: ["Identity:EmailPerAddressPerDay", "Identity:EmailPerIpPerDay", "Identity:EmailPerDay"] },
      { title: { fa: "سرویس پیامک", en: "SMS service" }, keys: ["Notification:SmsIr:TemplateId", "Notification:SmsIr:CodeParameter", "Notification:SmsIr:NoticeTemplateId", "Notification:SmsIr:NoticeParameter"] },
    ],
    advanced: ["Notification:SmsIr:TimeoutSeconds", "Notification:Smtp:TimeoutSeconds"],
  },
  {
    id: "bots", glyph: "bots",
    name: { fa: "بات‌ها و پیام‌ها", en: "Bots and messages" },
    help: { fa: "ساخت بات، پیام و دکمه، آنلاین بودن و نمونه‌کارها", en: "Making bots, messages and buttons, being online and the showcase" },
    groups: [
      { title: { fa: "ساخت بات", en: "Making bots" }, keys: ["Relay:MaxBotsPerBuilder", "Relay:MaxBotNameLength", "Relay:MaxBotDescriptionLength", "Relay:MaxBotIconKb", "Relay:MaxCommands", "Relay:MaxCommandDescriptionLength"] },
      { title: { fa: "پیام", en: "Messages" }, keys: ["Relay:MaxTextLength", "Relay:MaxCaptionLength", "Relay:MaxTextEntities", "Relay:MaxTableRows", "Relay:MaxTableColumns", "Relay:ChatActionSeconds", "Relay:SpeechEnabled"] },
      { title: { fa: "آیکن‌های دکمه", en: "Button icons" }, keys: ["Relay:MaxIconSvgKb", "Relay:MaxMessageIconsKb", "Relay:MaxButtonIcons", "Relay:MaxButtonIconKb", "Relay:ButtonIconMaxSide", "Relay:ButtonIconPixels", "Relay:ButtonIconUploadsPerHour", "Relay:ButtonIconConversions", "Relay:ButtonIconConvertSeconds"] },
      { title: { fa: "دکمه", en: "Buttons" }, keys: ["Relay:MaxKeyboardButtons", "Relay:MaxButtonTextLength", "Relay:MaxButtonUrlLength", "Relay:MaxCallbackDataBytes", "Relay:MaxCallbackAnswerLength", "Relay:CallbackAnswerSeconds"] },
      { title: { fa: "آنلاین بودن بات", en: "Being online" }, keys: ["Relay:BotOnlineSeconds", "Relay:BotSlowSeconds", "Relay:UpdateExpirySeconds"] },
      { title: { fa: "بات قفل‌شده", en: "Locked bots" }, keys: ["Relay:BotPasskeyHours", "Relay:BotRecoveryCodes", "Sites:BotPasskeyCheckMinutes", "Sites:BotPasskeyCodeSeconds"] },
      { title: { fa: "نمونه‌کارها", en: "Showcase" }, keys: ["Relay:ShowcaseCategories", "Relay:ShowcasePageSize", "Admin:ShowcaseNameMaxLength", "Admin:ShowcaseTextMaxLength", "Admin:ShowcasePictureMaxKb", "Admin:ShowcasePictureMaxSide"] },
    ],
    advanced: [
      "Relay:LatestCommandWins", "Relay:PollTimeoutDefaultSeconds", "Relay:PollTimeoutMaxSeconds", "Relay:MaxUpdatesPerPoll",
      "Relay:SpeechPackMb", "Relay:SpeechLoadSeconds", "Relay:SpeechWaitSeconds", "Relay:SpeechIdleSeconds", "Relay:SpeechFileMb", "Relay:SpeechFileSeconds",
      "Relay:ClientPressWaitSeconds", "Relay:ClientStatusRefreshSeconds", "Relay:ClientReconnectMinSeconds", "Relay:ClientReconnectMaxSeconds",
      "Relay:MaxMessagesPerSync", "Relay:MaxSyncPageKb", "Relay:MaxStreamsPerUser", "Relay:StreamHeartbeatSeconds", "Relay:StreamBufferSize",
      "Relay:OutboxPollSeconds", "Relay:OutboxBatchSize",
    ],
  },
  {
    id: "sites", glyph: "apps",
    name: { fa: "سایت‌ها و دامنه‌ها", en: "Sites and domains" },
    help: { fa: "ساخت سایت، دامنه‌ی شخصی، پیوند نمایشی و کلید عبور", en: "Making sites, own domains, demo links and passkeys" },
    groups: [
      { title: { fa: "ساخت سایت", en: "Making sites" }, keys: ["Sites:MaxSitesPerBuilder", "Sites:MaxNameLength", "Sites:ReservedNames"] },
      { title: { fa: "دامنه‌ی شخصی", en: "Own domains" }, keys: ["Sites:CustomDomainsEnabled", "Sites:CustomDomainsPerSite", "Sites:CustomDomainRecheckHours", "Sites:CustomDomainChecksPerMinute"] },
      { title: { fa: "درخواست و پاسخ", en: "Requests and answers" }, keys: ["Sites:MaxBodyMb", "Sites:MaxAnswerMb", "Sites:RequestTimeoutSeconds", "Sites:TrafficRequests", "Sites:TrafficPageSize"] },
      { title: { fa: "پیوند نمایشی", en: "Demo links" }, keys: ["Sites:DemoHours", "Sites:MaxDemosPerBuilder"] },
      { title: { fa: "کلید عبور", en: "Passkeys" }, keys: ["Sites:PasskeyLoginHours", "Sites:PasskeyDeviceDays", "Sites:PasskeyFreshMinutes", "Sites:PasskeyLinkMinutes", "Sites:PasskeyQrMinutes"] },
    ],
    advanced: [
      "Sites:Scheme", "Sites:MaxPendingPerAddress", "Sites:MaxQueuedPerAddress", "Sites:MaxFreeNameChecks", "Sites:DemoIdLength",
      "Sites:CustomDomainLookupSeconds", "Sites:CustomDomainDnsServers", "Sites:CertificateProbe",
      "Sites:PasskeyAddLoginMinutes", "Sites:PasskeyStateMinutes", "Sites:PasskeyCallsPerMinute",
    ],
  },
  {
    id: "data", glyph: "archive",
    name: { fa: "فایل، نگهداری داده و بکاپ", en: "Files, data and backup" },
    help: { fa: "اندازه‌ی فایل و مدت نگهداری فایل‌ها، گفت‌وگوها و گزارش‌ها", en: "File size, and how long files, chats and logs are kept" },
    groups: [
      { title: { fa: "فایل", en: "Files" }, keys: ["Relay:MaxFileSizeMb", "Relay:UserUploadMbPerDay", "Relay:FileRetentionDays", "Relay:FileViewMinutes"] },
      { title: { fa: "تاریخچه‌ی گفت‌وگو", en: "Chat history" }, keys: ["Relay:HistoryDays", "Relay:HistoryMessages", "Relay:MovedChatDays"] },
      { title: { fa: "گزارش و اعلان", en: "Logs and notices" }, keys: ["Admin:AccessLogRetentionDays", "Admin:AccessLogIntervalMinutes", "Notification:InboxDays"] },
      { title: { fa: "بکاپ", en: "Backup" }, keys: ["Admin:BackupMaxUploadMb"] },
    ],
    advanced: ["Relay:FileSweepMinutes", "Relay:HistorySweepMinutes", "Relay:ExpirySweepSeconds", "Admin:AccessLogSweepMinutes", "Notification:InboxSweepMinutes"],
  },
  {
    id: "notifications", glyph: "bell",
    name: { fa: "اعلان‌ها", en: "Notifications" },
    help: { fa: "صندوق اعلان، پیامک اعلان و اعلان روی دستگاه", en: "The inbox, notice SMS and notifications on devices" },
    groups: [
      { title: { fa: "صندوق و پیامک", en: "Inbox and SMS" }, keys: ["Notification:InboxPageSize", "Notification:InboxSmsPerDay", "Notification:InboxSmsLength"] },
      { title: { fa: "اعلان روی دستگاه", en: "On devices" }, keys: ["Notification:Push:MaxSubscriptionsPerUser", "Notification:Push:MaxBodyLength", "Notification:Push:TtlSeconds", "Notification:Push:AllowedHosts", "Notification:Push:Subject"] },
    ],
    advanced: ["Notification:Push:TimeoutSeconds", "Notification:Push:Workers", "Notification:Push:QueueSize", "Notification:Push:MaxEndpointLength"],
  },
  {
    id: "support", glyph: "chats",
    name: { fa: "پشتیبانی", en: "Support" },
    help: { fa: "پیام‌ها، ایمیل، مهمان‌ها و چالش ضد هرزنامه", en: "Messages, email, guests and the anti-spam challenge" },
    groups: [
      { title: { fa: "پیام", en: "Messages" }, keys: ["Admin:ContactPerAddressPerDay", "Admin:SupportRepliesPerTopicPerDay", "Admin:ContactMaxLength", "Admin:SupportSubjectMaxLength", "Admin:ContactNoticeLength"] },
      { title: { fa: "ایمیل", en: "Email" }, keys: ["Notification:SupportFromAddress", "Admin:SupportVerifyLinkMinutes", "Admin:SupportVerifyPerRecipientPerDay", "Admin:SupportVerifyPerAddressPerDay"] },
      { title: { fa: "مهمان", en: "Guests" }, keys: ["Admin:SupportGuestSessionDays", "Admin:SupportPendingDays"] },
      { title: { fa: "چالش", en: "Challenge" }, keys: ["Admin:SupportChallengeDigits", "Admin:SupportChallengeMinutes", "Admin:SupportChallengeAttempts", "Admin:SupportChallengePerAddressPerDay"] },
    ],
    advanced: ["Admin:SupportMailRetrySeconds"],
  },
  {
    id: "login-with-dalan", glyph: "key",
    name: { fa: "ورود با دالان", en: "Login with Dalan" },
    help: { fa: "برنامه‌هایی که با حساب دالان وارد می‌شوند", en: "Apps people log in to with their Dalan account" },
    groups: [
      { title: { fa: "برنامه‌ها", en: "Apps" }, keys: ["Identity:OAuthAppsPerOwner", "Identity:OAuthAppAddresses", "Identity:OAuthAppNameLength", "Identity:OAuthAppDescriptionLength", "Identity:OAuthAppLogoKb", "Identity:OAuthSignInLog"] },
      { title: { fa: "مدت ورود", en: "How long a login lasts" }, keys: ["Identity:OAuthTokenMinutes", "Identity:OAuthRefreshDays", "Identity:OAuthRequestMinutes", "Identity:OAuthFreshProofSeconds"] },
      { title: { fa: "ورود روی سایت‌ها", en: "Login on sites" }, keys: ["Sites:LoginCookieHours", "Sites:LoginStateMinutes"] },
    ],
    advanced: [
      "Identity:OAuthCallsPerMinute", "Identity:OAuthTokenCallsPerClient", "Identity:OAuthStepTries", "Identity:OAuthCodeSeconds",
      "Identity:OAuthKeyRotateDays", "Identity:OAuthKeyPublishHours", "Identity:OAuthKeyKeepDays",
    ],
  },
  {
    id: "agent", glyph: "terminal",
    name: { fa: "برنامه‌ی رابط دالان", en: "Dalan agent" },
    help: { fa: "نسخه، به‌روزرسانی و اتصال کامپیوتر کاربران", en: "The version, updates and connection of people's computers" },
    groups: [
      { title: { fa: "نسخه و به‌روزرسانی", en: "Version and updates" }, keys: ["Sites:AgentMinVersion", "Sites:AgentUpdateIdleSeconds", "Sites:AgentUpdateHealthSeconds", "Sites:AgentHaltFailurePercent", "Sites:AgentHaltMinReports", "Sites:AgentAlertsPerDay"] },
      { title: { fa: "اتصال", en: "Connection" }, keys: ["Sites:TunnelUrl", "Sites:SessionIdleSeconds", "Sites:AccessCheckSeconds"] },
    ],
    advanced: ["Sites:PollTimeoutSeconds", "Sites:WebSocketPingSeconds", "Sites:CloseWaitSeconds", "Sites:StreamChunkKb", "Sites:StreamWindow"],
  },
  {
    id: "website", glyph: "grid",
    name: { fa: "سایت دالان و پنل مدیریت", en: "Website and admin panel" },
    help: { fa: "نشانی‌های عمومی، آمار و جدول‌ها", en: "Public addresses, statistics and tables" },
    groups: [
      { title: { fa: "نشانی‌ها", en: "Addresses" }, keys: ["Admin:SiteUrl", "Admin:BotApiUrl"] },
      { title: { fa: "آمار و جدول‌ها", en: "Statistics and tables" }, keys: ["Admin:StatsTimeZone", "Admin:StatsMaxDays", "Admin:StatsTopPages", "Admin:PageSize"] },
    ],
    advanced: ["Admin:PagePathsPerDay", "Admin:PagePathMaxLength", "Admin:MaxSettingLength"],
  },
  {
    id: "limits", glyph: "sliders",
    name: { fa: "محدودیت درخواست‌ها", en: "Request limits" },
    help: { fa: "تعداد درخواست هر نشانی، بات و کاربر", en: "How many calls an address, a bot or a user may make" },
    groups: [
      { title: { fa: "هر نشانی", en: "Per address" }, keys: ["Dalan:IpRequestLimit", "Dalan:IpLimitWindowSeconds"] },
      { title: { fa: "هر بات و کاربر", en: "Per bot and user" }, keys: ["Relay:BotRequestLimit", "Relay:UserRequestLimit", "Relay:RateLimitWindowSeconds"] },
    ],
    advanced: [],
  },
];

const known = new Set(settingTopics.flatMap(topicKeys));

/** The last topic, only when the server lists a setting this client does not know, so a new one never disappears (ADM-19). */
const otherTopic: Omit<SettingTopic, "advanced" | "groups"> = {
  id: "other", glyph: "settings",
  name: { fa: "تنظیمات دیگر", en: "Other settings" },
  help: { fa: "تنظیم‌هایی که هنوز در موضوعی قرار نگرفته‌اند", en: "Settings that have no topic yet" },
};

export function topicKeys(topic: SettingTopic): string[] {
  return [...topic.groups.flatMap(group => group.keys), ...topic.advanced];
}

/** The topic of an address, or undefined. "other" needs the server's list, so it is known by name only. */
export function topicHead(id: string | undefined): Pick<SettingTopic, "id" | "glyph" | "name" | "help"> | undefined {
  return id === otherTopic.id ? otherTopic : settingTopics.find(topic => topic.id === id);
}

export interface TopicView {
  topic: Pick<SettingTopic, "id" | "glyph" | "name" | "help">;
  groups: { title: Text | null; settings: Setting[] }[];
  advanced: Setting[];
  changed: number;
}

/** The topics with the settings the server listed, in their order; a topic with none is left out. */
export function topicViews(settings: readonly Setting[]): TopicView[] {
  const byKey = new Map(settings.map(setting => [setting.key, setting]));
  const pick = (keys: readonly string[]) => keys.flatMap(key => byKey.get(key) ?? []);
  const views = settingTopics.map((topic): Omit<TopicView, "changed"> => ({
    topic,
    groups: topic.groups.map(group => ({ title: group.title, settings: pick(group.keys) })).filter(group => group.settings.length > 0),
    advanced: pick(topic.advanced),
  }));
  views.push({ topic: otherTopic, groups: [{ title: null, settings: settings.filter(setting => !known.has(setting.key)) }], advanced: [] });
  return views.map(view => ({ ...view, changed: viewSettings(view).filter(setting => setting.changed).length }))
    .filter(view => viewSettings(view).length > 0);
}

/** Every setting of a topic, in the order of its page. */
export function viewSettings(view: Pick<TopicView, "groups" | "advanced">): Setting[] {
  return [...view.groups.flatMap(group => group.settings), ...view.advanced];
}
