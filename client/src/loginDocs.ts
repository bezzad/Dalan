// CLI-191: the public reference of Sign in with Dalan, under the short steps of /guide/login. Pure data in both languages, so
// tests read it without a browser. Every address comes from the server's public settings; a sample app's address is made at run
// time, so the built client names no host (CLI-03). Only what the server really does (docs/implementation/oauth-claims.md).
// Text in `back quotes` is code: the page shows it left to right in monospace.
import type { Lang } from "./pages.ts";

/** One part of a section. */
export type DocBlock =
  | { kind: "p"; text: string }
  | { kind: "list"; items: string[] }
  | { kind: "steps"; items: string[] }
  | { kind: "code"; code: string }
  | { kind: "table"; label: string; head: string[]; rows: string[][] }
  | { kind: "examples" };

export interface DocSection { id: string; title: string; blocks: DocBlock[] }

/** The 23 sections, in their order (CLI-191). Their anchors are these ids. */
export const docSectionIds = [
  "what", "quick-start", "create-app", "callback-urls", "client-id-secret", "client-types", "code-pkce", "policies", "scopes",
  "consent", "tokens", "claims", "userinfo", "refresh", "logout", "discovery", "jwks", "errors", "security", "troubleshooting",
  "examples", "migration", "faq",
] as const;

/** CLI-191: the tested examples (client/examples/sign-in-with-dalan), as tabs. The build puts their text in one JSON file. */
export const exampleTabs: { name: string; file: string }[] = [
  { name: "TypeScript (Node.js)", file: "node/server.ts" },
  { name: "Browser: app.js", file: "browser/app.js" },
  { name: "Browser: index.html", file: "browser/index.html" },
  { name: "ASP.NET Core", file: "aspnet/Program.cs" },
  { name: "cURL", file: "curl/login.sh" },
];

/** Where the page loads the text of the examples from. */
export const examplesAddress = "/examples/sign-in-with-dalan.json";

/** The example's text as the page shows it: Dalan's own address in place of its placeholder. */
export function exampleText(code: string, issuer: string): string {
  return code.replaceAll("__DALAN_ISSUER__", issuer.replace(/\/+$/, ""));
}

/** AUTH-68: the acr value of a method policy, as the server writes it. */
export function acrOf(issuer: string, policy: string): string {
  return `${issuer.replace(/\/+$/, "")}/acr/${policy.toLowerCase().replaceAll("_", "-")}`;
}

/** CLI-191: every section of the reference in one language. `issuer` is Dalan's address (the public settings' site_url). */
export function loginDocs(lang: Lang, issuerAddress: string): DocSection[] {
  const s = (en: string, fa: string) => lang === "fa" ? fa : en;
  const issuer = issuerAddress.replace(/\/+$/, "");
  // Sample addresses of an app, made here so the built client holds no address (CLI-03, CLI-67).
  const https = "https:";
  const app = `${https}//shop.example`;
  const loopback = `http:${"//"}127.0.0.1`;
  const policy = `${issuer}/policy`;
  const t = (label: string, head: string[], rows: string[][]): DocBlock => ({ kind: "table", label, head, rows });
  const p = (en: string, fa: string): DocBlock => ({ kind: "p", text: s(en, fa) });
  const list = (items: [string, string][]): DocBlock => ({ kind: "list", items: items.map(([en, fa]) => s(en, fa)) });
  const code = (text: string): DocBlock => ({ kind: "code", code: text });
  const claim = (fields: Record<string, string | boolean>) => `\`${JSON.stringify(fields)}\``;

  return [
    {
      id: "what", title: s("What is Sign in with Dalan", "ورود با دالان چیست"), blocks: [
        p("Sign in with Dalan lets people log in to your website, app or tool with their Dalan account. It is standard OpenID Connect 1.0 on OAuth 2.0: the authorization code flow with PKCE (RFC 7636), refresh tokens and revocation (RFC 7009), RP-initiated logout, and amr values of RFC 8176. Use a library with support for PKCE S256 and query responses; ID tokens are RS256 by default (ES256 if you pick it).",
          "«ورود با دالان» به افراد اجازه می‌دهد با حساب دالان خود وارد وب‌سایت، برنامه یا ابزار شما شوند. این سرویس بر پایه‌ی OpenID Connect 1.0 و OAuth 2.0 کار می‌کند و از این قابلیت‌ها پشتیبانی می‌کند: روش کد مجوز با PKCE (RFC 7636)، توکن تازه‌سازی و ابطال (RFC 7009)، خروج به درخواست برنامه، و مقدارهای amr از RFC 8176. کتابخانه‌ای انتخاب کنید که از PKCE S256 و پاسخ در query پشتیبانی کند؛ برای امضای توکن شناسه، RS256 پیش‌فرض است و می‌توانید ES256 را هم انتخاب کنید."),
        list([
          ["Your app gets a stable id for each person (`sub`), made only for your app, and only the data the person allows.", "هر کاربر در برنامه‌ی شما یک شناسه‌ی ثابت و اختصاصی (`sub`) دارد. برنامه فقط اطلاعاتی را دریافت می‌کند که کاربر اجازه داده باشد."],
          ["You choose what an account must have (a verified email, a verified phone, or both) and how the person must prove it at login. Dalan checks both on its server and asks the person only the missing step.", "شما مشخص می‌کنید کدام اطلاعات حساب باید تأیید شده باشد (ایمیل، شماره‌ی موبایل یا هر دو) و کاربر هنگام ورود چگونه هویت خود را تأیید کند. دالان هر دو را روی سرور خود بررسی می‌کند و فقط مراحل باقی‌مانده را از کاربر می‌خواهد."],
          [`Dalan's address (the issuer): \`${issuer}\`.`, `آدرس دالان (issuer): \`${issuer}\`.`],
        ]),
      ],
    },
    {
      id: "quick-start", title: s("Quick start", "شروع سریع"), blocks: [
        p("Open My apps (`/dashboard/apps`), create a confidential login app for your server and register the exact callback your library displays. Pick `RS256`, including for older apps that still use `ES256`. Leave “Visitors log in with Dalan first” off when the app handles login.",
          "در «برنامه‌های من» (`/dashboard/apps`) برای سرور خود یک برنامه‌ی ورود محرمانه بسازید. آدرس بازگشت را دقیقاً از کتابخانه کپی کنید. `RS256` را انتخاب کنید، به‌ویژه اگر برنامه‌ی قدیمی هنوز از `ES256` استفاده می‌کند. وقتی خود برنامه ورود را انجام می‌دهد، «بازدیدکنندگان اول وارد دالان شوند» را خاموش بگذارید."),
        p("Copy these settings to the server. Fill in the ID and one-time secret and replace the sample address. Use the secret only for server-to-server calls. Never include it in browser code, a static build or a public environment variable. A browser-only app uses a public client and PKCE without a secret.",
          "این تنظیمات را روی سرور اعمال کنید. شناسه و رمزی را که فقط یک بار نمایش داده می‌شود وارد کنید و آدرس نمونه را عوض کنید. رمز فقط برای ارتباط سرورهاست. آن را در کد مرورگر، خروجی استاتیک یا متغیر عمومی نگذارید. برای برنامه‌ای که فقط در مرورگر اجرا می‌شود کلاینت عمومی و PKCE بدون رمز را انتخاب کنید."),
        code(`DALAN_ISSUER=${issuer}
DALAN_CLIENT_ID=
DALAN_CLIENT_SECRET=
CALLBACK_URL=${app}/callback`),
        p(`Discovery is at \`${issuer}/.well-known/openid-configuration\`. Use the same \`redirect_uri\` at both steps. Independent apps match HTTPS addresses exactly, including path, case, query and final slash. No fragment or user info. Only HTTP loopback (\`localhost\`, \`127.0.0.1\`, \`[::1]\`) permits a different port. A site client accepts paths on its own or active custom hosts outside \`/.dalan/\`, or HTTP on localhost for development.`,
          `سند تنظیمات در \`${issuer}/.well-known/openid-configuration\` است. در هر دو مرحله همان \`redirect_uri\` را بفرستید. در برنامه‌ی مستقل، آدرس HTTPS باید دقیقاً یکسان باشد، حتی مسیر، بزرگی و کوچکی حروف، پارامترها و اسلش آخر. بخش بعد از # و اطلاعات کاربر مجاز نیست. فقط در HTTP محلی (\`localhost\`، \`127.0.0.1\` و \`[::1]\`) درگاه می‌تواند تغییر کند. برای کلاینت سایت از میزبان خود سایت یا دامنه‌ی فعالش، خارج از \`/.dalan/\`، یا در توسعه از HTTP روی localhost استفاده کنید.`),
        p(`Need an email? Allow and request \`openid profile email\`, choose Verified email (\`VERIFIED_EMAIL\`) and keep \`ANY_SUPPORTED_METHOD\` for normal login. The person must also allow sharing. Check \`email\` and \`email_verified\`. The \`account_requirement\` field of \`${policy}\` describes the rule. Asking for \`dalan_account=VERIFIED_EMAIL\` on top of a phone requirement gives \`VERIFIED_EMAIL_AND_PHONE\`.`,
          `اگر ایمیل لازم دارید، \`openid profile email\` را فعال و درخواست کنید. «ایمیل تأییدشده» (\`VERIFIED_EMAIL\`) و برای ورود معمولی \`ANY_SUPPORTED_METHOD\` را انتخاب کنید. کاربر باید اجازه‌ی اشتراک‌گذاری آدرس ایمیل را هم بدهد. \`email\` و \`email_verified\` را بررسی کنید. فیلد \`account_requirement\` در \`${policy}\` قانون ورود را نشان می‌دهد. اگر موبایل الزامی باشد، با افزودن \`dalan_account=VERIFIED_EMAIL\` نتیجه \`VERIFIED_EMAIL_AND_PHONE\` است.`),
        t(s("Provider settings", "تنظیمات اتصال"), [s("Client", "کلاینت"), s("Setup", "تنظیم")], [
          ["PocketBase", s(`On the auth collection enable OAuth2 and choose OIDC (\`oidc\`). Copy the ID and secret, keep PKCE on and register \`/api/oauth2-redirect\` on the public PocketBase host for the all-in-one flow. If it asks for URLs, use \`${issuer}/oauth/authorize\`, \`${issuer}/oauth/token\` and \`${issuer}/oauth/userinfo\`. For manual exchange register the actual app callback instead.`,
            `برای مجموعه‌ی کاربران، OAuth2 و سپس OIDC (\`oidc\`) را فعال کنید. شناسه و رمز را وارد کنید و PKCE را روشن بگذارید. برای ورود خودکار، مسیر \`/api/oauth2-redirect\` را روی میزبان عمومی PocketBase ثبت کنید. اگر آدرس‌ها را جدا می‌خواهد، \`${issuer}/oauth/authorize\`، \`${issuer}/oauth/token\` و \`${issuer}/oauth/userinfo\` را بدهید. برای تبادل دستی، آدرس بازگشت خود برنامه را ثبت کنید.`)],
          ["Auth.js / NextAuth", s("In `providers` use `id: \"dalan\"`, `name: \"Dalan\"`, `type: \"oidc\"`, `issuer`, `clientId`, `clientSecret` and `checks: [\"pkce\", \"state\", \"nonce\"]`. The default Next.js callback is `/api/auth/callback/dalan`.",
            "در `providers` از `id: \"dalan\"`، `name: \"Dalan\"`، `type: \"oidc\"`، `issuer`، `clientId`، `clientSecret` و `checks: [\"pkce\", \"state\", \"nonce\"]` استفاده کنید. مسیر پیش‌فرض در Next.js برابر `/api/auth/callback/dalan` است.")],
          ["Node.js · openid-client", s("Call `discovery(new URL(issuer), clientId, clientSecret)`. For each `buildAuthorizationUrl` save the verifier, state and nonce in the login session. Pass them as `pkceCodeVerifier`, `expectedState` and `expectedNonce` to `authorizationCodeGrant`. See the Node tab above.",
            "از `discovery(new URL(issuer), clientId, clientSecret)` استفاده کنید. برای هر `buildAuthorizationUrl` مقادیر verifier، state و nonce را در نشست ورود نگه دارید و با نام‌های `pkceCodeVerifier`، `expectedState` و `expectedNonce` به `authorizationCodeGrant` بدهید. نمونه را در زبانه‌ی Node ببینید.")],
          ["Python · Authlib", s("Register a Flask client with `client_id`, `client_secret`, the discovery URL as `server_metadata_url` and `client_kwargs={\"scope\": \"openid profile email\", \"code_challenge_method\": \"S256\"}`. Use `authorize_redirect` at login and `authorize_access_token` at the callback.",
            "در Flask، کلاینت را با `client_id`، `client_secret`، آدرس سند تنظیمات در `server_metadata_url` و `client_kwargs={\"scope\": \"openid profile email\", \"code_challenge_method\": \"S256\"}` ثبت کنید. برای ورود `authorize_redirect` و برای بازگشت `authorize_access_token` را فراخوانی کنید.")],
          ["Keycloak", s("Add an OpenID Connect identity provider, import discovery, set the ID and secret, select PKCE S256 and register the redirect URI shown by Keycloak.",
            "ارائه‌دهنده‌ی OpenID Connect را اضافه و سند تنظیمات را وارد کنید. شناسه و رمز را بدهید، PKCE S256 را انتخاب و آدرس بازگشت نمایش‌داده‌شده را ثبت کنید.")],
          ["Spring Security", s("Use `issuer-uri`, `client-id`, `client-secret` and `authorization_code`. Enable PKCE (`requireProofKey`). Register `/login/oauth2/code/dalan` for registration ID `dalan`.",
            "از `issuer-uri`، `client-id`، `client-secret` و `authorization_code` استفاده کنید. PKCE (`requireProofKey`) را فعال کنید. برای شناسه‌ی `dalan` مسیر `/login/oauth2/code/dalan` را ثبت کنید.")],
          ["ASP.NET Core", s("Use `AddOpenIdConnect` with `Authority` set to the issuer, `ClientId`, `ClientSecret`, `ResponseType = \"code\"` and `UsePkce = true`. Register `/signin-oidc` unless you changed the callback.",
            "در `AddOpenIdConnect` آدرس صادرکننده را در `Authority` بگذارید و `ClientId`، `ClientSecret`، `ResponseType = \"code\"` و `UsePkce = true` را تنظیم کنید. مسیر پیش‌فرض `/signin-oidc` را ثبت کنید.")],
        ]),
        p("Check one complete login in six steps.", "یک ورود کامل را در شش مرحله بررسی کنید."),
        { kind: "steps", items: [
          s("Save the rules. Run Test login in My apps and check the algorithm and claims for your account.", "قوانین را ذخیره کنید. در «برنامه‌های من» «آزمایش ورود» را اجرا کنید و الگوریتم امضا و اطلاعات حسابتان را بررسی کنید."),
          s("Open a private window. Start a code login with PKCE `S256`, fresh `state` and `nonce`.", "در پنجره‌ی خصوصی، ورود با کد را با PKCE `S256` و `state` و `nonce` تصادفی جدید شروع کنید."),
          s("Check the return host, approve the requested fields and allow login.", "میزبان بازگشت را بررسی کنید، اطلاعات درخواستی را انتخاب کنید و اجازه‌ی ورود بدهید."),
          s("Check `state` and `iss`. Stop on a mismatch or `error`. Exchange the code once with the original `code_verifier`.", "`state` و `iss` را بررسی کنید. اگر مطابقت نداشتند یا `error` برگشت، ادامه ندهید. کد را یک بار با `code_verifier` اصلی مبادله کنید."),
          s("Validate the ID token signature, `iss`, `aud`, `exp`, `iat` and `nonce`. Start a session keyed by `(iss, sub)`.", "امضا و `iss`، `aud`، `exp`، `iat` و `nonce` توکن شناسه را بررسی کنید. نشست را با `(iss, sub)` بسازید."),
          s("Check Recent sign-ins for successful authorize and token steps. Repeat after logout and confirm the same `sub`.", "در «ورودهای اخیر» بررسی کنید که هر دو مرحله‌ی authorize و token موفق بوده‌اند. خارج شوید، دوباره وارد شوید و یکسان بودن `sub` را بررسی کنید."),
        ] },
        t(s("Troubleshooting", "عیب‌یابی"), [s("Symptom", "نشانه"), s("Cause", "علت"), s("Fix", "راه‌حل")], [
          ["`invalid_redirect_uri`", s("Different callback", "آدرس متفاوت"), s("Copy the exact URL, including its last slash.", "آدرس را با همان اسلش آخر کپی کنید.")],
          ["`401 invalid_client`", s("ID or secret mismatch", "شناسه یا رمز نادرست"), s("Check the ID and replace the secret on the server.", "شناسه را بررسی و رمز سرور را به‌روز کنید.")],
          ["`invalid_request`", s("Missing PKCE", "نبود PKCE"), s("Send `code_challenge` and `code_challenge_method=S256`.", "`code_challenge` و `code_challenge_method=S256` را بفرستید.")],
          ["`invalid_grant`", s("Used code or wrong verifier", "کد مصرف‌شده یا verifier اشتباه"), s("Start again and keep the original verifier and callback.", "دوباره شروع کنید و verifier و آدرس اصلی را نگه دارید.")],
          [s("Missing email", "نبود ایمیل"), s("Scope or consent missing", "دسترسی یا اجازه‌ی ناقص"), s("Enable `email` and request `prompt=consent`.", "`email` را فعال و `prompt=consent` را درخواست کنید.")],
          [s("App rejects a valid token", "برنامه توکن معتبر را نمی‌پذیرد"), s("Unexpected account rule", "قانون متفاوت حساب"), s("Compare `account_requirement` with the saved rules. If you accept stronger rules, check the verified fields.", "`account_requirement` را با قانون ذخیره‌شده مقایسه کنید. اگر قانون سخت‌گیرانه‌تر هم پذیرفتنی است، فیلدهای تأیید را بررسی کنید.")],
          ["`401 login_required` / HTML", s("Site login is on", "ورود اجباری سایت روشن است"), s("Turn it off for OIDC or open `login_url` in a browser.", "برای OIDC آن را خاموش کنید یا `login_url` را در مرورگر باز کنید.")],
        ]),
        code(`issuer          ${issuer}
discovery       ${issuer}/.well-known/openid-configuration
authorize       ${issuer}/oauth/authorize
token           ${issuer}/oauth/token
userinfo        ${issuer}/oauth/userinfo
jwks            ${issuer}/oauth/jwks
revoke          ${issuer}/oauth/revoke
logout          ${issuer}/oauth/logout`),
        p("The Examples section has a complete app in TypeScript, ASP.NET Core, the browser and cURL. Each one runs against a real Dalan server in the integration suite.",
          "بخش «نمونه‌ها» برای TypeScript، ASP.NET Core، مرورگر و cURL نمونه‌های کامل دارد. هر نمونه در آزمون یکپارچگی با یک سرور واقعی دالان اجرا می‌شود."),
      ],
    },
    {
      id: "create-app", title: s("Create an app", "ساخت برنامه"), blocks: [
        p("There are two kinds of client. Pick by where your app runs.", "از میان دو نوع کلاینت، گزینه‌ی مناسب را بر اساس محل اجرای برنامه انتخاب کنید."),
        list([
          ["A site on Dalan: in My apps open the site and turn on Login with Dalan. The client id is the site's name; the secret is shown once.", "سایتی روی دالان: در «برنامه‌های من» سایت را باز کنید و «ورود با دالان» را روشن کنید. شناسه‌ی کلاینت نام سایت است و رمز فقط یک بار نمایش داده می‌شود."],
          ["For an independent app, sign in as an approved builder and open My apps (`/dashboard/apps`). Register a login app, choose its type, add the exact callback URLs and allow only the scopes you need. Save the secret for a confidential client in your server’s secret store when it appears.", "برای برنامه‌ی مستقل، با حساب توسعه‌دهنده‌ی تأییدشده به «برنامه‌های من» (`/dashboard/apps`) بروید. برنامه‌ی ورود بسازید، نوع آن را انتخاب کنید، نشانی‌های دقیق بازگشت را وارد کنید و فقط دسترسی‌های لازم را فعال کنید. رمز کلاینت محرمانه را همان بار اول در مخزن امن سرور ذخیره کنید."],
          ["To automate registration, use the app API below with an access key from Dashboard › Access keys.", "برای ثبت خودکار، کلید دسترسی را از «داشبورد › کلیدهای دسترسی» بگیرید و از API زیر استفاده کنید."],
        ]),
        code(`curl -sS ${issuer}/api/oauth/apps \\
  -H "Authorization: Bearer $DALAN_KEY" -H "Content-Type: application/json" \\
  -d '{"name": "Shop", "description": "Our online shop", "client_type": "confidential",
       "redirect_uris": ["${app}/callback"], "post_logout_redirect_uris": ["${app}/"],
       "scopes": ["openid", "profile", "email"]}'`),
        p("The answer (201) has `client_id` (`dln_` and 22 characters) and, for a confidential app, `secret`, shown only this once. The same API lists (`GET /api/oauth/apps`), reads and edits (`GET` and `PUT /api/oauth/apps/{id}`), gives a new secret (`POST /api/oauth/apps/{id}/secret`), sets a logo (`PUT /api/oauth/apps/{id}/logo` with a PNG, JPEG or WebP body) and deletes (`DELETE /api/oauth/apps/{id}`). Deleting an app ends its consents, codes and tokens at once.",
          "پاسخ 201 شامل `client_id` (پیشوند `dln_` و ۲۲ نویسه) است. برای برنامه‌ی محرمانه، `secret` هم در همین پاسخ و فقط یک بار نمایش داده می‌شود. همین API فهرست (`GET /api/oauth/apps`)، خواندن و ویرایش (`GET` و `PUT /api/oauth/apps/{id}`)، رمز جدید (`POST /api/oauth/apps/{id}/secret`)، لوگو (`PUT /api/oauth/apps/{id}/logo` با بدنه‌ی PNG، JPEG یا WebP) و حذف (`DELETE /api/oauth/apps/{id}`) را دارد. حذف برنامه همه‌ی مجوزها، کدها و توکن‌های آن را بلافاصله باطل می‌کند."),
        t(s("App fields", "فیلدهای برنامه"), [s("Field", "فیلد"), s("Meaning", "معنا")], [
          ["`name`", s("Shown on the consent screen (up to 60 characters)", "روی صفحه‌ی رضایت نمایش داده می‌شود (تا ۶۰ نویسه)")],
          ["`description`", s("One line on the consent screen (up to 300 characters)", "یک خط روی صفحه‌ی رضایت (تا ۳۰۰ نویسه)")],
          ["`client_type`", s("`confidential` (a server with a secret) or `public` (PKCE only). Set once.", "`confidential` (سرور با رمز) یا `public` (فقط PKCE). فقط یک بار تعیین می‌شود.")],
          ["`redirect_uris`", s("Callback URLs, matched exactly (up to 10)", "آدرس‌های بازگشت، با تطبیق دقیق (تا ۱۰)")],
          ["`post_logout_redirect_uris`", s("Where logout may return, matched exactly", "آدرس‌های مجاز بازگشت پس از خروج، با تطبیق دقیق")],
          ["`scopes`", s("The scopes this app may ask for; `openid` is always allowed", "دسترسی‌هایی که برنامه می‌تواند درخواست کند؛ `openid` همیشه مجاز است")],
        ]),
        p("Each limit above is a setting of the server administrator; the numbers are the starting values.", "عددهای بالا مقادیر پیش‌فرض هستند. مدیر سرور می‌تواند این محدودیت‌ها را تغییر دهد."),
      ],
    },
    {
      id: "callback-urls", title: s("Callback URLs", "آدرس‌های بازگشت"), blocks: [
        list([
          [`An app returns only to a registered callback URL, compared as an exact string: \`${app}/callback?x=1\` is another address than \`${app}/callback\`.`, `آدرس بازگشت برنامه باید نویسه‌به‌نویسه با آدرس ثبت‌شده یکسان باشد. برای مثال، \`${app}/callback?x=1\` آدرسی غیر از \`${app}/callback\` است.`],
          [`A callback URL uses \`https\`. For apps on your own computer, \`http\` on \`127.0.0.1\`, \`[::1]\` or \`localhost\` works on any port (RFC 8252): register \`${loopback}/callback\` and use \`${loopback}:3000/callback\`.`, `آدرس بازگشت \`https\` است. برای برنامه‌های روی کامپیوتر خودتان، \`http\` روی \`127.0.0.1\`، \`[::1]\` یا \`localhost\` با هر پورتی کار می‌کند (RFC 8252): \`${loopback}/callback\` را ثبت کنید و \`${loopback}:3000/callback\` را به کار ببرید.`],
          ["A callback URL has no `#` part and no user name.", "آدرس بازگشت نباید شامل بخش `#` یا نام کاربری باشد."],
          ["A Dalan site accepts any path on its own address or active domains. You can also test on `localhost` over HTTP.", "برای سایت دالان، هر مسیری روی آدرس سایت یا دامنه‌های فعالش مجاز است. برای آزمایش می‌توانید از `localhost` با HTTP هم استفاده کنید."],
          ["The token step must send the same `redirect_uri` as the authorize step.", "در مرحله‌ی token همان `redirect_uri` مرحله‌ی authorize را بفرستید."],
          ["A wrong callback URL is refused on Dalan's own page, so nothing goes to an address you did not register.", "دالان خطای آدرس بازگشت نامعتبر را در صفحه‌ی خودش نمایش می‌دهد و چیزی به آدرس ثبت‌نشده نمی‌فرستد."],
        ]),
      ],
    },
    {
      id: "client-id-secret", title: s("Client ID and secret", "شناسه و رمز کلاینت"), blocks: [
        list([
          ["The client id is public: it is in every authorize address. An app's id starts with `dln_`; a site's client id is the site's name.", "شناسه‌ی کلاینت عمومی است و در هر آدرس authorize هست. شناسه‌ی برنامه با `dln_` شروع می‌شود؛ شناسه‌ی کلاینت سایت نام سایت است."],
          ["The secret (43 characters) is shown once. Dalan keeps only its SHA-256 hash. Keep it in your server's secret store, never in a repository or a page.", "رمز (۴۳ نویسه) فقط یک بار نمایش داده می‌شود. دالان فقط هش SHA-256 آن را نگه می‌دارد. آن را در مخزن امن رمزهای سرور نگه دارید، هرگز در مخزن کد یا صفحه‌ی وب."],
          ["A new secret stops the old one at once. Update your server immediately after rotation.", "رمز جدید رمز قبلی را بی‌درنگ از کار می‌اندازد. پس از ساخت رمز جدید، بلافاصله آن را روی سرور خود به‌روز کنید."],
          ["A confidential client sends its secret with HTTP Basic (`client_secret_basic`: id and secret, each form-encoded) or in the form (`client_secret_post`). A public client sends only `client_id` (`none`).", "کلاینت محرمانه رمز خود را با HTTP Basic (`client_secret_basic`: شناسه و رمز، هر کدام form-encoded) یا در فرم (`client_secret_post`) می‌فرستد. کلاینت عمومی فقط `client_id` را می‌فرستد (`none`)."],
        ]),
      ],
    },
    {
      id: "client-types", title: s("Public and confidential clients", "کلاینت عمومی و محرمانه"), blocks: [
        t(s("Client types", "نوع کلاینت"), [s("Type", "نوع"), s("Runs", "کجا اجرا می‌شود"), s("Proves itself with", "خود را چطور ثابت می‌کند")], [
          ["`confidential`", s("Your server", "سرور شما"), s("The secret and PKCE", "رمز و PKCE")],
          ["`public`", s("A browser page, a phone or desktop app, a command line tool", "صفحه‌ی مرورگر، برنامه‌ی موبایل یا دسکتاپ، ابزار خط فرمان"), s("PKCE only; it has no secret", "فقط PKCE؛ رمزی ندارد")],
        ]),
        list([
          ["Use confidential whenever a server of yours swaps the code. A secret in a page or an app package is readable by anyone.", "اگر سرور شما کد مجوز را به توکن تبدیل می‌کند، کلاینت محرمانه را انتخاب کنید. رمز داخل صفحه یا بسته‌ی برنامه را هر کسی می‌تواند بخواند."],
          ["The type is fixed when the app is made. A public app that sends a secret is refused (401 `invalid_client`), so a wrong setup shows at once.", "نوع هنگام ساخت برنامه تعیین می‌شود. برنامه‌ی عمومی که رمز بفرستد رد می‌شود (401 `invalid_client`) تا تنظیم نادرست فوراً دیده شود."],
          ["A public app in the browser calls the token and revoke addresses from its own origin: Dalan allows the origins of its callback URLs (CORS). The discovery and the JWKS are open to every origin. A browser app reads the person's claims from the ID token; the UserInfo address is for servers.", "برنامه‌ی عمومی در مرورگر از مبدأ (origin) خودش به آدرس‌های token و revoke درخواست می‌فرستد. دالان در تنظیمات CORS مبدأ آدرس‌های بازگشت ثبت‌شده را مجاز می‌داند. discovery و JWKS برای همه‌ی originها باز است. برنامه‌ی مرورگری اطلاعات کاربر را از توکن شناسه می‌خواند؛ آدرس UserInfo برای سرورهاست."],
        ]),
      ],
    },
    {
      id: "code-pkce", title: s("Authorization code with PKCE", "کد مجوز با PKCE"), blocks: [
        p("1. Make a random `code_verifier` (43 to 128 characters of A-Z, a-z, 0-9, `-._~`) and its `code_challenge` = base64url(SHA-256(verifier)), 43 characters. 2. Send the browser to the authorize address. 3. Swap the code within a minute.",
          "۱. یک `code_verifier` تصادفی (۴۳ تا ۱۲۸ نویسه از A-Z، a-z، 0-9 و `-._~`) و `code_challenge` آن = base64url(SHA-256(verifier))، با ۴۳ نویسه، بسازید. ۲. مرورگر را به آدرس authorize بفرستید. ۳. ظرف یک دقیقه کد را به توکن تبدیل کنید."),
        t(s("Authorize parameters", "پارامترهای authorize"), [s("Parameter", "پارامتر"), s("Value", "مقدار")], [
          ["`response_type`", s("`code` (needed)", "`code` (لازم)")],
          ["`client_id`", s("Your client id (needed)", "شناسه‌ی کلاینت شما (لازم)")],
          ["`redirect_uri`", s("A registered callback URL (needed)", "یک آدرس بازگشت ثبت‌شده (لازم)")],
          ["`scope`", s("Space separated; must hold `openid`", "مقادیر را با فاصله جدا کنید. `openid` الزامی است")],
          ["`code_challenge`, `code_challenge_method`", s("The S256 challenge and `S256` (needed)", "چالش S256 و `S256` (لازم)")],
          ["`state`", s("A random value; it comes back as it is. Check it.", "یک مقدار تصادفی؛ بدون تغییر برمی‌گردد. آن را بررسی کنید.")],
          ["`nonce`", s("A random value; it comes back in the ID token. Check it.", "یک مقدار تصادفی؛ در توکن شناسه برمی‌گردد. آن را بررسی کنید.")],
          ["`prompt`", s("`none` (no screen at all), `login` (log in again), `consent` (ask again)", "`none` (هیچ صفحه‌ای)، `login` (ورود دوباره)، `consent` (پرسش دوباره)")],
          ["`max_age`", s("Maximum login age in seconds. Older sessions require a new login", "حداکثر زمان مجاز از آخرین ورود به ثانیه. پس از آن کاربر باید دوباره وارد شود")],
          ["`acr_values`", s("Dalan acr values only make the method policy stronger, never weaker", "مقادیر acr دالان فقط می‌توانند شرایط احراز هویت را سخت‌گیرانه‌تر کنند")],
          ["`dalan_account`", s("One account policy (for example `VERIFIED_EMAIL`): adds to the app's own, never weaker. An account that cannot meet it is asked for the missing step; with `prompt=none` you get `interaction_required`, never a token. An unknown value is `invalid_request`.", "شرطی مانند `VERIFIED_EMAIL` به شرایط حساب در برنامه اضافه می‌شود و نمی‌تواند آن‌ها را کاهش دهد. در صورت نیاز، کاربر باید مرحله‌ی باقی‌مانده را تکمیل کند. با `prompt=none` در این حالت به‌جای توکن خطای `interaction_required` دریافت می‌کنید. مقدار ناشناخته باعث خطای `invalid_request` می‌شود.")],
        ]),
        code(`${issuer}/oauth/authorize?response_type=code&client_id=<client id>
  &redirect_uri=<callback URL, encoded>&scope=openid%20profile
  &state=<random>&nonce=<random>&code_challenge=<S256 challenge>&code_challenge_method=S256`),
        p("Check `state` and `iss` on success and on `error`. Accept exactly one of `code` or `error`. Reject missing, repeated or mismatched security parameters. End the pending login once and exchange only a successful code.",
          "در پاسخ موفق و در حالت `error`، هر دو مقدار `state` و `iss` را بررسی کنید. فقط یکی از `code` یا `error` باید باشد. پارامتر امنیتی ناقص، تکراری یا ناسازگار را نپذیرید. درخواست ورود را یک بار مصرف کنید و فقط در صورت موفقیت کد را مبادله کنید."),
        p("Dalan logs the person in, asks any missing step, shows the consent screen, and sends the browser to `redirect_uri?code=…&state=…&iss=…` (in the query). The code works once and expires after 60 seconds by default. A code used twice also ends every token made from it.",
          "دالان پس از ورود، فقط مراحل باقی‌مانده را از کاربر می‌خواهد، صفحه‌ی رضایت را نشان می‌دهد و مرورگر را به `redirect_uri?code=…&state=…&iss=…` (در query) می‌فرستد. کد یک‌بارمصرف است و به‌طور پیش‌فرض پس از ۶۰ ثانیه منقضی می‌شود. استفاده‌ی دوباره از کد، همه‌ی توکن‌های صادرشده با آن را باطل می‌کند."),
        code(`curl -sS ${issuer}/oauth/token -u "$CLIENT_ID:$CLIENT_SECRET" \\
  -d grant_type=authorization_code -d "code=$CODE" -d "code_verifier=$VERIFIER" \\
  --data-urlencode "redirect_uri=$CALLBACK_URL"`),
        p("The answer is JSON: `access_token`, `token_type` (`Bearer`), `expires_in` (seconds), `id_token`, `scope`, and `refresh_token` when `offline_access` was allowed.",
          "پاسخ JSON است: `access_token`، `token_type` (`Bearer`)، `expires_in` (ثانیه)، `id_token`، `scope` و در صورت تأیید دسترسی `offline_access`، فیلد `refresh_token`."),
      ],
    },
    {
      id: "policies", title: s("Authentication and verification policies", "سیاست‌های احراز هویت و تأیید"), blocks: [
        p("Each client has two policies. Dalan's server checks both at authorize, at the token step and at every refresh; nothing in a request can make them weaker. Every client starts with `ANY_DALAN_ACCOUNT` and `ANY_SUPPORTED_METHOD`.",
          "هر کلاینت دو سیاست دارد. سرور دالان هر دو را در authorize، در مرحله‌ی token و در هر تازه‌سازی بررسی می‌کند و هیچ چیز در درخواست نمی‌تواند آن‌ها را ضعیف کند. هر کلاینت با `ANY_DALAN_ACCOUNT` و `ANY_SUPPORTED_METHOD` شروع می‌شود."),
        list([
          ["The account policy says what the account must have: a contact (email, phone) verified by Dalan's own code. A contact the person typed but never proved counts as not verified.", "سیاست حساب مشخص می‌کند کدام اطلاعات تماس (ایمیل یا شماره‌ی موبایل) باید با کد دالان تأیید شده باشد. صرفاً وارد کردن این اطلاعات به‌معنای تأیید آن‌ها نیست."],
          ["The authentication policy says how the person must prove it at this login: a code sent to the account's verified email (`email`) or by SMS to its verified phone (`sms`), within the proof age (`max_auth_age`, 600 seconds unless you set it). A password, GitHub, Google, a passkey or a trusted device sign the person in, and are never an email or phone proof.", "سیاست احراز هویت روش تأیید کاربر را در همین ورود مشخص می‌کند. کاربر باید کد ارسالی به ایمیل تأییدشده (`email`) یا شماره‌ی موبایل تأییدشده (`sms`) را در مهلت تعیین‌شده (`max_auth_age`، پیش‌فرض ۶۰۰ ثانیه) وارد کند. ورود با رمز عبور، GitHub، Google، کلید عبور یا دستگاه مورد اعتماد به‌تنهایی ایمیل یا شماره‌ی موبایل را تأیید نمی‌کند."],
          ["The two add up: `VERIFIED_EMAIL` with `PHONE_AUTHENTICATION` needs a verified email and a fresh SMS code.", "هر دو شرط هم‌زمان اعمال می‌شوند. برای نمونه، `VERIFIED_EMAIL` همراه `PHONE_AUTHENTICATION` یعنی ایمیل تأییدشده و یک کد پیامکی جدید."],
          ["Dalan asks only for missing steps (add or prove an email or phone), with your app's name and the reason, then goes on with the same login. Cancel sends `error=access_denied` back. Each Dalan account stays its own: a contact of another account is refused, never merged.", "دالان نام برنامه و دلیل درخواست را نشان می‌دهد و از کاربر می‌خواهد فقط مرحله‌ی باقی‌مانده (افزودن یا تأیید ایمیل یا شماره‌ی موبایل) را انجام دهد. سپس فرایند ورود ادامه پیدا می‌کند. «لغو» `error=access_denied` را برمی‌گرداند. اطلاعات تماس متعلق به حساب دیگر پذیرفته نمی‌شود و حساب‌ها هنگام ورود ادغام نمی‌شوند."],
          ["A policy that needs codes the server cannot send (for example SMS on a server with no SMS provider) is refused when you save it (`method_unavailable`), and a login answers `temporarily_unavailable`.", "سیاستی که به کدهایی نیاز دارد که سرور نمی‌تواند بفرستد (مثلاً پیامک روی سروری بدون ارائه‌دهنده‌ی پیامک) هنگام ذخیره رد می‌شود (`method_unavailable`) و ورود پاسخ `temporarily_unavailable` می‌دهد."],
        ]),
        p("In My apps (`/dashboard/apps`), open the site or independent app, choose both login rules and check the preview before saving. To automate this step, use your access key and client ID.", "در «برنامه‌های من» (`/dashboard/apps`)، سایت یا برنامه‌ی مستقل را باز کنید، هر دو قانون ورود را انتخاب کنید و پیش از ذخیره، پیش‌نمایش را بررسی کنید. برای خودکارسازی این کار از کلید دسترسی و شناسه‌ی کلاینت استفاده کنید."),
        code(`curl -sS -X PUT ${issuer}/api/oauth/clients/$CLIENT_ID/rules \\
  -H "Authorization: Bearer $DALAN_KEY" -H "Content-Type: application/json" \\
  -d '{"account_policy": "VERIFIED_PHONE", "method_policy": "PHONE_AUTHENTICATION",
       "max_auth_age": 60, "phone_allowed": false}'`),
        t(s("Account policy: when the account meets it", "سیاست حساب: چه زمانی حساب آن را دارد"),
          [s("Account policy", "سیاست حساب"), s("Met when", "برقرار است وقتی")], [
            ["`ANY_DALAN_ACCOUNT`", s("Always", "همیشه")],
            ["`VERIFIED_EMAIL`", s("The email is verified (phone: any state)", "ایمیل تأیید شده باشد، صرف‌نظر از وضعیت شماره‌ی موبایل")],
            ["`VERIFIED_PHONE`", s("The phone is verified (email: any state)", "شماره‌ی موبایل تأیید شده باشد، صرف‌نظر از وضعیت ایمیل")],
            ["`VERIFIED_EMAIL_OR_PHONE`", s("At least one of the two is verified", "دست‌کم یکی از این دو تأییدشده است")],
            ["`VERIFIED_EMAIL_AND_PHONE`", s("Both are verified", "هر دو تأییدشده‌اند")],
          ]),
        p("Each contact is in one of three states: none, not verified, verified. Only verified counts, so for example `VERIFIED_EMAIL_OR_PHONE` with an unverified email and no phone asks the person to prove the email or add a phone.",
          "ایمیل و شماره‌ی موبایل هر کدام سه وضعیت دارند، ثبت‌نشده، تأییدنشده یا تأییدشده. فقط مورد تأییدشده پذیرفته می‌شود. برای مثال، اگر کاربر ایمیل تأییدنشده دارد و شماره‌ای ثبت نکرده، با شرط `VERIFIED_EMAIL_OR_PHONE` باید ایمیلش را تأیید کند یا شماره‌ی موبایل اضافه کند."),
        t(s("All ten policies", "هر ده سیاست"), [s("Policy", "سیاست"), s("Who logs in, and what is asked", "چه کسی وارد می‌شود و چه خواسته می‌شود"), s("Result in the tokens", "نتیجه در توکن‌ها"), s("Policy claim (sample)", "claim سیاست (نمونه)")], [
          ["`ANY_DALAN_ACCOUNT`", s("Every account; nothing more", "تمام حساب‌ها، بدون شرط اضافی"), s("`account_satisfied` is true", "مقدار `account_satisfied` درست است"), claim({ account_requirement: "ANY_DALAN_ACCOUNT", account_satisfied: true, email_verified: false })],
          ["`VERIFIED_EMAIL`", s("Accounts with a verified email; others add or prove one", "حساب‌های دارای ایمیل تأییدشده؛ سایر کاربران باید ایمیل اضافه یا تأیید کنند"), s("`email_verified` is true in the policy claim", "مقدار `email_verified` در claim سیاست درست است"), claim({ account_requirement: "VERIFIED_EMAIL", account_satisfied: true, email_verified: true })],
          ["`VERIFIED_PHONE`", s("Accounts with a verified phone; others add or prove one by SMS", "حساب‌های دارای تلفن تأییدشده؛ سایر کاربران باید شماره‌ی موبایل اضافه و با پیامک تأیید کنند"), s("`phone_verified` true in the policy claim", "مقدار `phone_verified` در claim سیاست برابر `true` است"), claim({ account_requirement: "VERIFIED_PHONE", account_satisfied: true, phone_verified: true })],
          ["`VERIFIED_EMAIL_OR_PHONE`", s("Accounts with either; others pick one to add or prove", "حساب‌های دارای ایمیل یا شماره‌ی موبایل تأییدشده. سایر کاربران یکی را برای افزودن یا تأیید انتخاب می‌کنند"), s("At least one of the two flags is true", "دست‌کم یکی از دو مقدار درست است"), claim({ account_requirement: "VERIFIED_EMAIL_OR_PHONE", account_satisfied: true, email_verified: false, phone_verified: true })],
          ["`VERIFIED_EMAIL_AND_PHONE`", s("Accounts with both; others complete the missing one", "حساب‌های دارای هر دو؛ سایر کاربران باید تأیید موارد باقی‌مانده را تکمیل کنند"), s("Both flags are true", "هر دو مقدار درست است"), claim({ account_requirement: "VERIFIED_EMAIL_AND_PHONE", account_satisfied: true, email_verified: true, phone_verified: true })],
          ["`ANY_SUPPORTED_METHOD`", s("Any way of login Dalan offers", "همه‌ی روش‌های ورود دالان"), s("`amr` lists the methods used", "`amr` روش‌های به‌کاررفته را دارد"), claim({ authentication_requirement: "ANY_SUPPORTED_METHOD", authentication_satisfied: true })],
          ["`EMAIL_AUTHENTICATION`", s("A fresh code to the verified email", "یک کد جدید به ایمیل تأییدشده"), s("`amr` has `email`; `acr` email-authentication", "`amr` شامل `email`؛ `acr` email-authentication"), claim({ authentication_requirement: "EMAIL_AUTHENTICATION", authentication_satisfied: true })],
          ["`PHONE_AUTHENTICATION`", s("A fresh SMS code to the verified phone", "یک کد پیامکی جدید به تلفن تأییدشده"), s("`amr` has `sms`; `acr` phone-authentication", "`amr` شامل `sms`؛ `acr` phone-authentication"), claim({ authentication_requirement: "PHONE_AUTHENTICATION", authentication_satisfied: true })],
          ["`EMAIL_OR_PHONE_AUTHENTICATION`", s("A fresh code by email or by SMS, as the person picks", "یک کد جدید با ایمیل یا پیامک، به انتخاب فرد"), s("`amr` has `email` or `sms`", "`amr` شامل `email` یا `sms`"), claim({ authentication_requirement: "EMAIL_OR_PHONE_AUTHENTICATION", authentication_satisfied: true })],
          ["`BOTH_EMAIL_AND_PHONE_AUTHENTICATION`", s("A fresh email code and a fresh SMS code", "یک کد ایمیلی جدید و یک کد پیامکی جدید"), s("`amr` has `email` and `sms`", "`amr` شامل `email` و `sms`"), claim({ authentication_requirement: "BOTH_EMAIL_AND_PHONE_AUTHENTICATION", authentication_satisfied: true })],
        ]),
        p("Use cases:", "نمونه‌های کاربردی:"),
        t(s("Use cases", "نمونه‌های کاربردی"), [s("App", "برنامه"), s("Account policy", "سیاست حساب"), s("Authentication policy", "سیاست احراز هویت"), s("Why", "چرا")], [
          [s("A public forum", "انجمن عمومی"), "`ANY_DALAN_ACCOUNT`", "`ANY_SUPPORTED_METHOD`", s("Anyone with an account may post; no contact needed", "هر کاربر دارای حساب می‌تواند مطلب بنویسد. اطلاعات تماس لازم نیست")],
          [s("A newsletter", "خبرنامه"), "`VERIFIED_EMAIL`", "`ANY_SUPPORTED_METHOD`", s("The letters go to a proven address; ask the `email` scope", "خبرنامه به ایمیل تأییدشده ارسال می‌شود. دسترسی `email` را درخواست کنید")],
          [s("A delivery service", "سرویس تحویل"), "`VERIFIED_PHONE`", "`ANY_SUPPORTED_METHOD`", s("The courier calls a proven number; enable phone number sharing and ask `phone`", "پیک با شماره‌ی تأییدشده تماس می‌گیرد. دسترسی به شماره‌ی موبایل را فعال و `phone` را درخواست کنید")],
          [s("Email or phone", "ایمیل یا تلفن"), "`VERIFIED_EMAIL_OR_PHONE`", "`ANY_SUPPORTED_METHOD`", s("One proven way to reach the person is enough", "یک راه تأییدشده برای تماس با فرد کافی است")],
          [s("Both", "هر دو"), "`VERIFIED_EMAIL_AND_PHONE`", "`ANY_SUPPORTED_METHOD`", s("Receipts by email and alerts by SMS", "رسید با ایمیل و هشدار با پیامک")],
          [s("A new phone proof every time", "تأیید شماره‌ی موبایل در هر ورود"), "`VERIFIED_PHONE`", "`PHONE_AUTHENTICATION`", s("Set `max_auth_age` to 60 and send `prompt=login`: each login needs a new SMS code", "`max_auth_age` را ۶۰ بگذارید و `prompt=login` بفرستید: هر ورود یک کد پیامکی جدید می‌خواهد")],
        ]),
        p("A verified contact means only that the person could read a code sent to that email or phone. It proves no legal identity (a name, a national id, an age). And `email_verified` or `phone_verified` does not tell how the person logged in this time: read `amr` and `acr` for that, or set an authentication policy.",
          "تأیید اطلاعات تماس فقط نشان می‌دهد کاربر به کد ارسالی به ایمیل یا شماره‌ی موبایل دسترسی داشته است. این تأیید هویت قانونی او (نام، کد ملی یا سن) را ثابت نمی‌کند. مقادیر `email_verified` و `phone_verified` روش ورود فعلی را نشان نمی‌دهند. برای تعیین روش ورود، `amr` و `acr` را بررسی کنید یا سیاست احراز هویت تعیین کنید."),
      ],
    },
    {
      id: "scopes", title: s("Scopes", "دسترسی‌ها (Scopes)"), blocks: [
        t(s("Scopes", "دسترسی‌ها (Scopes)"), [s("Scope", "Scope"), s("Gives", "می‌دهد")], [
          ["`openid`", s("Needed. The ID token, `sub` and the policy claim", "لازم. توکن شناسه، `sub` و claim سیاست")],
          ["`profile`", s("`name`, and `preferred_username` when the person set one", "`name`، و `preferred_username` اگر فرد آن را تعیین کرده باشد")],
          ["`email`", s("`email` and `email_verified`, when the person ticks it", "`email` و `email_verified`، وقتی فرد آن را تیک بزند")],
          ["`phone`", s("`phone_number` (E.164) and `phone_number_verified`, when the client allows phone sharing and the user agrees", "`phone_number` (E.164) و `phone_number_verified`، اگر دسترسی به شماره‌ی موبایل برای کلاینت فعال باشد و کاربر اجازه دهد")],
          ["`offline_access`", s("A refresh token; the consent screen says so", "توکن تازه‌سازی؛ این دسترسی در صفحه‌ی رضایت نمایش داده می‌شود")],
        ]),
        p("Dalan leaves out any other scope, and any scope an app's owner did not allow for it.", "دالان درخواست دسترسی‌های ناشناخته یا غیرمجاز برای برنامه را نادیده می‌گیرد."),
      ],
    },
    {
      id: "consent", title: s("Consent and privacy", "رضایت و حریم خصوصی"), blocks: [
        list([
          ["The consent screen shows your app's name, logo, one line and the host it returns to, the person's name, and what the app gets. Allow and Deny are equal choices; Deny sends `error=access_denied` back.", "در صفحه‌ی رضایت، نام و نشان برنامه، توضیح کوتاه آن، میزبان بازگشت، نام کاربر و اطلاعات درخواستی برنامه نمایش داده می‌شود. دو گزینه‌ی «اجازه می‌دهم» و «اجازه نمی‌دهم» به یک اندازه در دسترس‌اند. انتخاب «اجازه نمی‌دهم» خطای `error=access_denied` را برمی‌گرداند."],
          ["The email and the phone each have their own tick, off by default. Without the tick the claim is not sent.", "اشتراک‌گذاری ایمیل و شماره‌ی موبایل دو گزینه‌ی جداگانه دارد. هر دو در ابتدا غیرفعال‌اند. فقط اطلاعاتی ارسال می‌شود که کاربر انتخاب کند."],
          ["The phone is sent only with the `phone` scope, the client's phone switch (`phone_allowed`) and the person's tick.", "برای دریافت شماره‌ی موبایل باید `phone_allowed` فعال باشد، کلاینت دسترسی `phone` را درخواست کند و کاربر اجازه دهد."],
          ["The consent is kept per person and client; the next login skips the screen until you ask for more, the owner of a site changes, or you send `prompt=consent`.", "رضایت هر کاربر برای هر کلاینت جداگانه ذخیره می‌شود. در ورودهای بعدی این صفحه فقط وقتی نمایش داده می‌شود که دسترسی بیشتری درخواست کنید، صاحب سایت تغییر کند یا `prompt=consent` بفرستید."],
          ["The person sees every app they allowed in Login and security and can remove it there. That ends its codes and tokens at once, and the next login asks again.", "کاربر در «ورود و امنیت» فهرست برنامه‌های مجاز را می‌بیند و می‌تواند دسترسی هر کدام را لغو کند. با لغو دسترسی، کدها و توکن‌های آن برنامه بلافاصله باطل می‌شوند و در ورود بعدی دوباره از کاربر اجازه گرفته می‌شود."],
          ["`sub` is made for each client, so two apps cannot match their users by it.", "`sub` برای هر کلاینت جدا ساخته می‌شود، پس دو برنامه نمی‌توانند کاربرانشان را با آن تطبیق دهند."],
        ]),
      ],
    },
    {
      id: "tokens", title: s("ID tokens and access tokens", "توکن شناسه و توکن دسترسی"), blocks: [
        t(s("Tokens", "توکن‌ها"), [s("Token", "توکن"), s("Form", "شکل"), s("Life", "عمر"), s("Use", "کاربرد")], [
          [s("Code", "کد"), s("Opaque, one use", "مبهم، یک‌بارمصرف"), s("60 s", "۶۰ ثانیه"), s("The token step, once", "مرحله‌ی token، یک بار")],
          [s("ID token", "توکن شناسه"), s("JWT, RS256 (or ES256, per app), `kid` = RFC 7638 thumbprint", "JWT، RS256 (یا ES256، برای هر برنامه)، `kid` = اثر انگشت RFC 7638"), s("10 min (`exp`)", "۱۰ دقیقه (`exp`)"), s("Check it once at login; then use your own session", "یک بار هنگام ورود بررسی کنید؛ سپس از نشست برنامه‌ی خود استفاده کنید")],
          [s("Access token", "توکن دسترسی"), s("Opaque, 43 characters", "مبهم، ۴۳ نویسه"), s("10 min", "۱۰ دقیقه"), s("Only UserInfo; never read inside it", "فقط UserInfo؛ هرگز محتوای آن را نخوانید")],
          [s("Refresh token", "توکن تازه‌سازی"), s("Opaque, one use, rotated", "مبهم، یک‌بارمصرف، چرخشی"), s("30 days from the login", "۳۰ روز از ورود"), s("New tokens without a new login", "توکن‌های جدید بدون ورود دوباره")],
        ]),
        p("Dalan keeps only SHA-256 hashes of codes, tokens and secrets in the token store. The life of each is a setting of the server administrator; the numbers are the starting values.",
          "دالان فقط هش SHA-256 کدها، توکن‌ها و رمزها را نگه می‌دارد و مدیر سرور می‌تواند مدت اعتبار هر یک را تغییر دهد. اعداد جدول، مقدارهای پیش‌فرض هستند."),
      ],
    },
    {
      id: "claims", title: s("Token claims reference", "مرجع claimهای توکن"), blocks: [
        p("Where: I = ID token, U = UserInfo. Life: login = fixed at the login, a refresh keeps it; now = read from the account when the answer is made.",
          "در جدول، I نشانه‌ی توکن شناسه و U نشانه‌ی UserInfo است. مقدار login هنگام ورود تعیین می‌شود و با تازه‌سازی تغییر نمی‌کند. مقدار now هنگام تهیه‌ی پاسخ از حساب کاربر خوانده می‌شود."),
        t(s("Claims", "Claimها"), [s("Claim", "Claim"), s("Where", "کجا"), s("Needs", "نیاز"), s("Life", "عمر"), s("Meaning", "معنا")], [
          ["`iss`", "I", "—", "—", `\`${issuer}\``],
          ["`sub`", "I, U", "—", s("stable", "پایدار"), s("The person's id for this client only (43 characters)", "شناسه‌ی فرد فقط برای همین کلاینت (۴۳ نویسه)")],
          ["`aud`", "I", "—", "—", s("Your client id (one audience)", "شناسه‌ی کلاینت شما (یک مخاطب)")],
          ["`exp`, `iat`, `nbf`", "I", "—", s("token", "توکن"), s("Seconds since 1970; by default `exp` = `iat` + 10 min", "ثانیه از ۱۹۷۰؛ به‌طور پیش‌فرض `exp` = `iat` + ۱۰ دقیقه")],
          ["`nonce`", "I", s("you sent it", "شما فرستادید"), s("code only", "فقط کد"), s("The value you sent; never in a refreshed ID token", "مقدار ارسالی شما که در توکن شناسه‌ی حاصل از تازه‌سازی وجود ندارد")],
          ["`auth_time`", "I", "—", "login", s("When the person last proved who they are", "زمان آخرین احراز هویت کاربر")],
          ["`acr`", "I", "—", "login", s("The met authentication policy", "سیاست احراز هویت اعمال‌شده")],
          ["`amr`", "I", "—", "login", s("The methods really used (below)", "روش‌های استفاده‌شده در این ورود (جدول زیر)")],
          ["`name`, `preferred_username`", "I, U", "`profile`", "now", s("Display name; user name when set", "نام نمایشی و در صورت ثبت، نام کاربری")],
          ["`email`, `email_verified`", "I, U", s("`email` + tick", "`email` + تیک"), "now", s("`email_verified` is true only with Dalan's own proof", "مقدار `email_verified` فقط پس از تأیید ایمیل از طریق دالان برابر `true` است")],
          ["`phone_number`, `phone_number_verified`", "I, U", s("`phone` + switch + tick", "`phone` + کلید + تیک"), "now", s("E.164; verified only with Dalan's own proof", "E.164؛ فقط تأیید شماره از طریق دالان معتبر است")],
          [`\`${policy}\``, "I, U", s("always", "همیشه"), s("now; `authentication_satisfied`: login", "now؛ `authentication_satisfied`: login"), s("The policy evidence (below)", "نتیجه‌ی بررسی سیاست‌ها (در ادامه)")],
        ]),
        p("A missing claim never means verified. The policy claim contains no contact details and needs no extra scope.", "اگر claim وجود ندارد، وضعیت را تأییدشده فرض نکنید. claim سیاست شامل ایمیل یا شماره نیست و به دسترسی اضافه نیاز ندارد."),
        code(`"${policy}": {
  "account_requirement": "VERIFIED_PHONE", "account_satisfied": true,
  "authentication_requirement": "PHONE_AUTHENTICATION", "authentication_satisfied": true,
  "email_verified": false, "phone_verified": true
}`),
        t(s("amr values", "مقدارهای amr"), ["`amr`", s("Meaning", "معنا")], [
          ["`pwd`", s("Password (RFC 8176)", "رمز عبور (RFC 8176)")],
          ["`sms`", s("SMS code to the phone (RFC 8176)", "کد پیامکی به تلفن (RFC 8176)")],
          ["`email`", s("Code or link to the email (Dalan)", "کد یا پیوند به ایمیل (دالان)")],
          ["`github`, `google`", s("Login with that account (Dalan)", "ورود با آن حساب (دالان)")],
          ["`totp`", s("Authenticator app code (Dalan); also `otp`", "کد برنامه‌ی احراز هویت (دالان)؛ همراه `otp`")],
          ["`otp`", s("A one-time code: authenticator or recovery code (RFC 8176)", "کد یک‌بارمصرف: برنامه‌ی احراز هویت یا کد بازیابی (RFC 8176)")],
          ["`mfa`", s("Two kinds of factor really used (RFC 8176)", "استفاده از دو عامل متفاوت برای ورود (RFC 8176)")],
        ]),
        p(`\`acr\` is \`${acrOf(issuer, "ANY_SUPPORTED_METHOD")}\` and so on: Dalan's address, \`/acr/\`, and the authentication policy in lower case with dashes. The discovery lists all five.`,
          `\`acr\` برابر \`${acrOf(issuer, "ANY_SUPPORTED_METHOD")}\` و مانند آن است: آدرس دالان، \`/acr/\` و سیاست احراز هویت با حروف کوچک و خط تیره. discovery هر پنج مقدار را دارد.`),
      ],
    },
    {
      id: "userinfo", title: s("UserInfo", "اطلاعات کاربر (UserInfo)"), blocks: [
        code(`curl -sS ${issuer}/oauth/userinfo -H "Authorization: Bearer <access token>"`),
        list([
          ["`GET` or `POST`, with the access token as a Bearer header. The answer is JSON with `sub`, the claims the scopes and ticks allow, and the policy claim.", "`GET` یا `POST`، با توکن دسترسی در سرآیند Bearer. پاسخ JSON شامل `sub`، اطلاعات مجاز طبق دسترسی‌ها و رضایت کاربر و claim سیاست است."],
          ["Check that `sub` equals the one in the validated ID token before using the response.", "پیش از استفاده از پاسخ، مطمئن شوید `sub` با مقدار آن در توکن شناسه‌ی معتبر یکسان است."],
          ["UserInfo reflects contact changes, removal and loss of verification immediately. Refresh checks the account policy again. `auth_time`, `amr` and `acr` are in the ID token.", "تغییر، حذف یا لغو تأیید ایمیل و تلفن بلافاصله در UserInfo دیده می‌شود. هنگام تازه‌سازی، دالان دوباره شرایط حساب را بررسی می‌کند. `auth_time`، `amr` و `acr` در توکن شناسه هستند."],
          ["A wrong or ended token gets 401 with `WWW-Authenticate: Bearer error=\"invalid_token\"`.", "برای توکن نامعتبر یا منقضی‌شده پاسخ 401 با `WWW-Authenticate: Bearer error=\"invalid_token\"` برگردانده می‌شود."],
        ]),
      ],
    },
    {
      id: "refresh", title: s("Refresh tokens", "توکن تازه‌سازی"), blocks: [
        p("Ask for `offline_access` and the token answer has a `refresh_token`. Swap it for new tokens:", "`offline_access` را درخواست کنید تا در پاسخ token مقدار `refresh_token` را دریافت کنید. برای گرفتن توکن‌های جدید از آن استفاده کنید:"),
        code(`curl -sS ${issuer}/oauth/token -u "$CLIENT_ID:$CLIENT_SECRET" \\
  -d grant_type=refresh_token --data-urlencode "refresh_token=$REFRESH_TOKEN"`),
        list([
          ["Each answer has a new refresh token; the old one is spent. A spent one sent again ends the whole family (every token of that login): 400 `invalid_grant`.", "در هر پاسخ یک توکن تازه‌سازی جدید دریافت می‌کنید. ارسال دوباره‌ی توکن قبلی باعث ابطال همه‌ی توکن‌های همان ورود و دریافت خطای 400 `invalid_grant` می‌شود."],
          ["The default family lifetime is 30 days from login. Rotation keeps the original expiry.", "مهلت همه‌ی توکن‌های یک ورود به‌طور پیش‌فرض ۳۰ روز است. با تعویض توکن مهلت تمدید نمی‌شود."],
          ["A refresh checks again: the client, the consent, the account and both policies. A tick taken back drops that claim. Any failure is 400 `invalid_grant`: log the person in again.", "دالان هنگام تازه‌سازی، کلاینت، رضایت کاربر، حساب و هر دو سیاست را دوباره بررسی می‌کند. اگر کاربر مجوزی را لغو کرده باشد، اطلاعات مربوط به آن حذف می‌شود. در صورت خطا، پاسخ 400 `invalid_grant` دریافت می‌کنید و کاربر باید دوباره وارد شود."],
          ["A refresh is not a new login: `auth_time`, `amr` and `acr` stay, and there is no `nonce`.", "هنگام تازه‌سازی، مقادیر `auth_time`، `amr` و `acr` ثابت می‌مانند و `nonce` ارسال نمی‌شود."],
          ["`scope` may ask for the same scopes or fewer; more is 400 `invalid_scope` and the refresh token stays unused.", "`scope` می‌تواند همان دسترسی‌ها یا بخشی از آن‌ها را درخواست کند. درخواست دسترسی بیشتر باعث خطای 400 `invalid_scope` می‌شود و توکن تازه‌سازی مصرف نمی‌شود."],
          ["A public client sends `client_id` in place of the secret.", "کلاینت عمومی به‌جای رمز، `client_id` را می‌فرستد."],
        ]),
      ],
    },
    {
      id: "logout", title: s("Logout and revocation", "خروج و ابطال"), blocks: [
        p("Logout (RP-initiated logout): send the browser to", "خروج (به درخواست برنامه): مرورگر را به آدرس زیر هدایت کنید"),
        code(`${issuer}/oauth/logout?id_token_hint=<ID token>&post_logout_redirect_uri=<a registered logout URL>&state=<random>`),
        list([
          ["Dalan asks the person whether to log out of Dalan too; Dalan's session ends only on Yes. Then the browser comes back with the same `state`.", "دالان از فرد می‌پرسد آیا از دالان هم خارج شود؛ نشست دالان فقط با «بله» پایان می‌یابد. سپس مرورگر با همان `state` برمی‌گردد."],
          ["`client_id` in place of the hint also works. A hint Dalan did not give to your client, or an address you did not register, is refused on Dalan's page.", "`client_id` به‌جای hint هم کار می‌کند. hint که دالان به کلاینت شما نداده یا آدرسی که ثبت نکرده‌اید روی صفحه‌ی دالان رد می‌شود."],
          ["Your own session and tokens are yours to end: revoke the refresh token.", "مسئولیت پایان دادن به نشست برنامه و ابطال توکن‌ها با شماست. توکن تازه‌سازی را باطل کنید."],
        ]),
        p("Revocation (RFC 7009):", "ابطال (RFC 7009):"),
        code(`curl -sS ${issuer}/oauth/revoke -u "$CLIENT_ID:$CLIENT_SECRET" --data-urlencode "token=$TOKEN"`),
        list([
          ["A refresh token ends its family; an access token ends alone. The answer is always 200, also for an unknown token.", "ابطال توکن تازه‌سازی همه‌ی توکن‌های همان ورود را باطل می‌کند. ابطال توکن دسترسی فقط روی همان توکن اثر دارد. پاسخ همیشه 200 است، حتی برای توکن ناشناخته."],
          ["Wrong client authentication is 401 `invalid_client`.", "احراز هویت نادرست کلاینت 401 `invalid_client` است."],
          ["Tokens also end at once when the person removes your app, the owner turns the client off, an admin suspends the account, or the account is deleted.", "اگر کاربر دسترسی برنامه را لغو کند، مالک کلاینت را غیرفعال کند، مدیر حساب را تعلیق کند یا حساب حذف شود، توکن‌ها بلافاصله باطل می‌شوند."],
        ]),
      ],
    },
    {
      id: "discovery", title: s("Discovery", "کشف تنظیمات (Discovery)"), blocks: [
        code(`curl -sS ${issuer}/.well-known/openid-configuration`),
        p(`\`issuer\` is \`${issuer}\`. The document lists every address above, \`response_types_supported\` (\`code\`), \`response_modes_supported\` (\`query\`), \`grant_types_supported\`, \`subject_types_supported\` (\`pairwise\`), \`id_token_signing_alg_values_supported\` (\`RS256\`, \`ES256\`), \`scopes_supported\`, \`claims_supported\`, \`code_challenge_methods_supported\` (\`S256\`), \`acr_values_supported\`, \`amr_values_supported\`, \`prompt_values_supported\`, the client authentication methods, \`revocation_endpoint\` and \`end_session_endpoint\`. Libraries read it by themselves; cache it for a day.`,
          `\`issuer\` برابر \`${issuer}\` است. این سند همه‌ی آدرس‌های بالا، \`response_types_supported\` (\`code\`)، \`response_modes_supported\` (\`query\`)، \`grant_types_supported\`، \`subject_types_supported\` (\`pairwise\`)، \`id_token_signing_alg_values_supported\` (\`RS256\`، \`ES256\`)، \`scopes_supported\`، \`claims_supported\`، \`code_challenge_methods_supported\` (\`S256\`)، \`acr_values_supported\`، \`amr_values_supported\`، \`prompt_values_supported\`، روش‌های احراز هویت کلاینت، \`revocation_endpoint\` و \`end_session_endpoint\` را دارد. کتابخانه‌ها خودشان آن را می‌خوانند؛ آن را یک روز نگه دارید.`),
      ],
    },
    {
      id: "jwks", title: s("JWKS and validation", "JWKS و بررسی توکن"), blocks: [
        p(`The keys are at \`${issuer}/oauth/jwks\` (RSA for RS256 and EC P-256 for ES256; each has its \`kid\`). Check every ID token before you trust it:`, `کلیدها در \`${issuer}/oauth/jwks\` هستند (RSA برای RS256 و EC P-256 برای ES256؛ هر کدام با \`kid\` خود). هر توکن شناسه را پیش از اعتماد بررسی کنید:`),
        { kind: "steps", items: [
          s("Split the JWT; the header's `alg` must be the one of your app in My apps: `RS256` (the default) or `ES256`.", "JWT را جدا کنید؛ `alg` سرآیند باید همان الگوریتم برنامه‌ی شما در «برنامه‌های من» باشد: `RS256` (پیش‌فرض) یا `ES256`."),
          s("Take the key with the header's `kid` from the JWKS. An unknown `kid`: fetch the JWKS again once.", "کلید متناظر با `kid` سرآیند را در JWKS پیدا کنید. اگر `kid` ناشناخته بود، JWKS را یک بار دیگر دریافت کنید."),
          s("Check the signature with that key.", "امضا را با آن کلید بررسی کنید."),
          s(`\`iss\` must be \`${issuer}\` and \`aud\` your client id.`, `\`iss\` باید \`${issuer}\` و \`aud\` شناسه‌ی کلاینت شما باشد.`),
          s("`exp` must be in the future and `iat` not far in it (allow a minute of clock skew).", "`exp` باید بعد از زمان فعلی باشد و `iat` نباید بیش از یک دقیقه از زمان فعلی جلوتر باشد."),
          s("`nonce` must be the value you sent with this login.", "`nonce` باید مقداری باشد که با همین ورود فرستادید."),
        ] },
        list([
          ["By default, keys rotate every 90 days. A new key is in the JWKS 24 hours before it signs, and an old one stays 7 days after it stopped. Pick the key by `kid`, never the first one. `sub` stays the same.", "در حالت پیش‌فرض کلیدها هر ۹۰ روز عوض می‌شوند. کلید جدید ۲۴ ساعت پیش از امضا در JWKS است و کلید قدیمی ۷ روز پس از توقف می‌ماند. کلید را با `kid` انتخاب کنید، نه اولی. `sub` ثابت می‌ماند."],
          ["A maintained library does all of this; the TypeScript and browser examples show it in a few lines with Web Crypto.", "کتابخانه‌ای که به‌روز نگه داشته می‌شود این بررسی‌ها را انجام می‌دهد؛ نمونه‌های TypeScript و مرورگر آن را در چند خط با Web Crypto نشان می‌دهند."],
        ]),
      ],
    },
    {
      id: "errors", title: s("Errors", "خطاها"), blocks: [
        t(s("Errors back at your callback URL", "خطاهایی که به آدرس بازگشت شما می‌رسند"), [s("error", "error"), s("Meaning", "معنا")], [
          ["`access_denied`", s("The person said no or cancelled a step, or a step failed too many times", "کاربر اجازه نداد، مرحله‌ای را لغو کرد یا تعداد تلاش‌های ناموفق در یک مرحله از حد مجاز گذشت")],
          ["`invalid_request`", s("PKCE is missing or wrong, `prompt=none` with another value, or a bad `max_age`", "PKCE نیست یا نادرست است، `prompt=none` با مقدار دیگر، یا `max_age` نادرست")],
          ["`invalid_scope`", s("`scope` has no `openid`", "`scope` شامل `openid` نیست")],
          ["`unsupported_response_type`", s("`response_type` is not `code`", "`response_type` برابر `code` نیست")],
          ["`login_required`, `consent_required`, `interaction_required`", s("`prompt=none`, and Dalan needs a login, a consent or a step", "`prompt=none` و دالان به ورود، رضایت یا یک مرحله نیاز دارد")],
          ["`temporarily_unavailable`", s("The client's policy needs codes this server cannot send now", "سیاست کلاینت کدهایی می‌خواهد که این سرور اکنون نمی‌تواند بفرستد")],
        ]),
        p("Each comes with your `state` and `iss` (RFC 9207), as a code does. A wrong `client_id` or callback URL is shown on Dalan's page (`invalid_client`, `invalid_redirect_uri`) and never sent to an address.",
          "هر کدام مانند کد همراه `state` شما و `iss` (RFC 9207) می‌آید. `client_id` یا آدرس بازگشت نادرست روی صفحه‌ی دالان نشان داده می‌شود (`invalid_client`، `invalid_redirect_uri`) و هرگز به آدرسی فرستاده نمی‌شود."),
        t(s("Errors of the token, revoke and UserInfo addresses", "خطاهای آدرس‌های token، revoke و UserInfo"), [s("Answer", "پاسخ"), s("Meaning", "معنا")], [
          ["400 `invalid_request`", s("Not a form, or a missing field", "درخواست در قالب فرم نیست یا یکی از فیلدهای لازم را ندارد")],
          ["400 `unsupported_grant_type`", s("Only `authorization_code` and `refresh_token`", "فقط `authorization_code` و `refresh_token`")],
          ["400 `invalid_grant`", s("A wrong, used or old code; another `redirect_uri` or verifier; a refresh token that is wrong, spent or ended; a policy no longer met", "کد یا توکن تازه‌سازی نامعتبر، مصرف‌شده یا منقضی‌شده است، `redirect_uri` یا verifier مطابقت ندارد یا شرایط سیاست دیگر برقرار نیست")],
          ["400 `invalid_scope`", s("A refresh asked for more scopes", "درخواست دسترسی بیشتر هنگام تازه‌سازی")],
          ["401 `invalid_client`", s("Token or revoke with a wrong, unknown or missing client id or secret, or a secret sent by a public app; the code stays unspent", "token یا revoke با شناسه یا رمز نادرست، ناشناخته یا جاافتاده، یا رمزی که برنامه‌ی عمومی فرستاده؛ کد مصرف نمی‌شود")],
          ["401 `invalid_token`", s("UserInfo with a wrong or ended access token", "UserInfo با توکن دسترسی نادرست یا منقضی‌شده")],
          ["429 `rate_limited`", s("Too many calls in a minute from one address, or token calls for one client; wait the `Retry-After` seconds", "تعداد درخواست‌ها از یک نشانی در دقیقه یا درخواست‌های token یک کلاینت از حد مجاز گذشته است. به تعداد ثانیه‌های مشخص‌شده در `Retry-After` صبر کنید")],
        ]),
        p("Every error body is JSON: `error` and an English `error_description` for you, never for the person.", "بدنه‌ی هر خطا JSON است: `error` و یک `error_description` انگلیسی برای توسعه‌دهنده است. این توضیح برای نمایش به کاربر نیست."),
      ],
    },
    {
      id: "security", title: s("Security best practices", "بهترین شیوه‌های امنیتی"), blocks: [
        list([
          ["Swap the code on your server whenever you can (confidential). Keep the secret in a secret store; give a new one when someone may have seen it.", "در صورت امکان، کد را روی سرور خود به توکن تبدیل کنید (کلاینت محرمانه). رمز را در مخزن امن رمزهای سرور نگه دارید؛ اگر ممکن است کسی آن را دیده باشد، رمز جدید بگیرید."],
          ["Never put a secret in a page, a phone app or a repository. A browser or phone app is public and uses PKCE only.", "هرگز رمز را در صفحه، برنامه‌ی موبایل یا مخزن کد نگذارید. برنامه‌ی مرورگر یا موبایل عمومی است و فقط PKCE دارد."],
          ["Use a new `state`, `nonce` and verifier for each login; keep them in the person's session and check them at the callback.", "برای هر ورود `state`، `nonce` و verifier جدید بسازید؛ آن‌ها را در نشست فرد نگه دارید و در آدرس بازگشت بررسی کنید."],
          ["At the callback, check that `iss` equals the discovery `issuer` before you use the code (RFC 9207), so an answer of another provider is never taken for Dalan's.", "در آدرس بازگشت پیش از به کار بردن کد بررسی کنید `iss` برابر `issuer` سند discovery باشد (RFC 9207) تا پاسخ ارائه‌دهنده‌ی دیگری را به‌اشتباه به دالان نسبت ندهید."],
          ["Register exact callback URLs, only on `https` (loopback only on your own computer).", "آدرس‌های بازگشت دقیق را فقط روی `https` ثبت کنید (loopback فقط روی کامپیوتر خودتان)."],
          ["Check every ID token (JWKS and validation). Trust `sub` as the id; an email or phone can change or move.", "هر توکن شناسه را بررسی کنید (JWKS و بررسی توکن). `sub` را شناسه بدانید؛ ایمیل یا تلفن ممکن است تغییر کند یا جابه‌جا شود."],
          ["Keep a unique `(iss, sub)` pair for each external identity. If an email already belongs to a local account, ask the person to sign in to that account, choose to link and authenticate with Dalan. Bind the request to that local session. Never merge on an email or phone match.", "برای هر هویت خارجی زوج یکتای `(iss, sub)` را نگه دارید. اگر ایمیل از قبل حساب محلی دارد، کاربر باید وارد همان حساب شود، پیوند را انتخاب کند و در دالان احراز هویت کند. درخواست را به همان نشست محلی وابسته کنید. حساب‌ها را به‌خاطر یکسان بودن ایمیل یا تلفن ادغام نکنید."],
          ["Ask only the scopes you use; ask `offline_access` only when you call Dalan without the person.", "فقط دسترسی‌های موردنیاز را درخواست کنید. `offline_access` برای زمانی است که برنامه باید در غیاب کاربر با دالان ارتباط داشته باشد."],
          ["Put the rule in the client's policy, not in your code alone: Dalan then checks it on every login and refresh.", "علاوه بر کد برنامه، قانون را در سیاست کلاینت هم ثبت کنید تا دالان آن را در هر ورود و تازه‌سازی بررسی کند."],
          ["Keep tokens out of logs and addresses. Revoke the refresh token at logout.", "توکن‌ها را از گزارش‌ها و آدرس‌ها دور نگه دارید. هنگام خروج توکن تازه‌سازی را باطل کنید."],
        ]),
      ],
    },
    {
      id: "troubleshooting", title: s("Troubleshooting", "رفع اشکال"), blocks: [
        t(s("Troubleshooting", "رفع اشکال"), [s("You see", "می‌بینید"), s("Do", "انجام دهید")], [
          [s("Dalan's page says the return address is not allowed", "صفحه‌ی دالان می‌گوید آدرس بازگشت مجاز نیست"), s("Send the callback URL exactly as registered (scheme, host, path, query, trailing slash)", "آدرس بازگشت را دقیقاً همان‌طور که ثبت شده بفرستید (scheme، میزبان، مسیر، query، اسلش آخر)")],
          [s("`error=invalid_request` at the callback", "`error=invalid_request` در آدرس بازگشت"), s("Send `code_challenge` (43 characters) and `code_challenge_method=S256`", "`code_challenge` (۴۳ نویسه) و `code_challenge_method=S256` را بفرستید")],
          [s("400 `invalid_grant` from the token step", "400 `invalid_grant` از مرحله‌ی token"), s("Swap within 60 s, once; same `redirect_uri`; the verifier of this login", "ظرف ۶۰ ثانیه کد را فقط یک بار با همان `redirect_uri` و verifier همین ورود به توکن تبدیل کنید")],
          [s("401 `invalid_client` from the token step", "401 `invalid_client` از مرحله‌ی token"), s("Send the right client id and secret (Basic or form), or no secret for a public app", "شناسه و رمز درست کلاینت را بفرستید (Basic یا فرم)، یا برای برنامه‌ی عمومی بدون رمز")],
          [s("A library says the response mode is wrong", "کتابخانه می‌گوید response mode نادرست است"), s("Set the response mode to `query` (ASP.NET Core: `ResponseMode = \"query\"`)", "response mode را `query` بگذارید (ASP.NET Core: `ResponseMode = \"query\"`)")],
          [s("No `email` in the token", "`email` در توکن نیست"), s("Ask the `email` scope; the person must tick it; an app must allow `email` in its scopes", "دسترسی `email` را برای برنامه فعال و درخواست کنید. کاربر هم باید اجازه دهد")],
          [s("No `phone_number`", "`phone_number` نیست"), s("Enable phone number sharing (`phone_allowed`), ask `phone`, and the person ticks it", "دسترسی به شماره‌ی موبایل را فعال کنید (`phone_allowed`) و `phone` را درخواست کنید. کاربر هم باید اجازه دهد")],
          [s("A browser app gets a CORS error at the token step", "برنامه‌ی مرورگری در مرحله‌ی token خطای CORS می‌گیرد"), s("Use a public app, serve the page from the origin of one of its callback URLs, and send no secret", "از کلاینت عمومی استفاده کنید، صفحه را از مبدأ یکی از آدرس‌های بازگشت آن ارائه دهید و رمزی نفرستید")],
          [s("The signature does not check", "تأیید امضا ناموفق است"), s("Pick the key by `kid`; fetch the JWKS again for a new `kid`; a library that cannot check ES256 needs RS256 (the default; change it in My apps)", "کلید را با `kid` انتخاب کنید؛ برای `kid` جدید JWKS را دوباره بگیرید؛ کتابخانه‌ای که ES256 را بررسی نمی‌کند RS256 لازم دارد (پیش‌فرض؛ در «برنامه‌های من» عوض کنید)")],
          [s("`iss` does not match", "`iss` مطابقت ندارد"), s(`Use \`${issuer}\` exactly, with no slash at the end`, `دقیقاً \`${issuer}\` را بدون اسلش آخر به کار ببرید`)],
          [s("The person is asked to log in again", "از فرد خواسته می‌شود دوباره وارد شود"), s("`prompt=login`, a small `max_age` or the client's proof age asks for it; that is the policy working", "ورود دوباره می‌تواند به‌دلیل `prompt=login`، مقدار کم `max_age` یا پایان مهلت اعتبار تأیید در تنظیمات کلاینت باشد")],
        ]),
      ],
    },
    {
      id: "examples", title: s("Examples", "نمونه‌ها"), blocks: [
        p("Choose a client type and allow `openid` and `profile`. Register the callback shown in the example. Each integration test signs in against Dalan and checks the resulting `sub`.",
          "نوع کلاینت را انتخاب کنید، دسترسی‌های `openid` و `profile` را فعال کنید و آدرس بازگشت نمونه را ثبت کنید. تست هر نمونه با دالان وارد می‌شود و شناسه‌ی `sub` را بررسی می‌کند."),
        list([
          ["TypeScript on Node.js 24 or later needs no dependencies. Set the four environment variables, run `node server.ts`, then open `/login`. Use a confidential app with a callback at `/callback`.", "برای TypeScript، نسخه‌ی ۲۴ یا جدیدتر Node.js کافی است. یک برنامه‌ی محرمانه با مسیر بازگشت `/callback` بسازید. چهار متغیر محیطی را تنظیم کنید، `node server.ts` را اجرا کنید و `/login` را باز کنید."],
          ["Browser: a public app with PKCE and no secret; `index.html` is its page and callback.", "مرورگر: برنامه‌ی عمومی با PKCE و بدون رمز؛ `index.html` صفحه و آدرس بازگشت آن است."],
          ["ASP.NET Core: Microsoft's OpenIdConnect handler (`Microsoft.AspNetCore.Authentication.OpenIdConnect`), login and logout.", "ASP.NET Core: هندلر OpenIdConnect مایکروسافت (`Microsoft.AspNetCore.Authentication.OpenIdConnect`)، ورود و خروج."],
          ["cURL: the whole flow by hand for a public app, with `jq` and `openssl`.", "cURL: اجرای دستی همه‌ی مراحل برای برنامه‌ی عمومی، با `jq` و `openssl`."],
        ]),
        { kind: "examples" },
      ],
    },
    {
      id: "migration", title: s("Migration guide", "راهنمای مهاجرت"), blocks: [
        list([
          ["From another OpenID Connect provider: change the issuer, client id and secret; set the response mode to `query`; turn PKCE (S256) on. The `sub` values are new, so link each person once (for example: they log in with the old provider, then with Dalan, and you keep both ids).", "از ارائه‌دهنده‌ی دیگر OpenID Connect: issuer، شناسه و رمز کلاینت را عوض کنید؛ response mode را `query` بگذارید؛ PKCE (S256) را روشن کنید. مقدارهای `sub` جدیدند، پس هر فرد را یک بار پیوند دهید (مثلاً یک بار با ارائه‌دهنده‌ی قبلی و سپس با دالان وارد شود و شما هر دو شناسه را نگه دارید)."],
          ["From the site proxy login (`X-Dalan-User`) to your own login: turn Login with Dalan on for the site and follow the Quick start. Treat `sub` as a new id and link it to your users at their next login.", "از ورود پراکسی سایت (`X-Dalan-User`) به ورود خودتان: «ورود با دالان» را برای سایت روشن کنید و «شروع سریع» را دنبال کنید. `sub` را شناسه‌ی جدید بدانید و در ورود بعدی آن را به حساب کاربر مربوطه متصل کنید."],
          ["From a site client to an app (to leave the site's address): `sub` is made for each client id, so the app gives new values. Keep the site client on while people log in once with each, then turn it off.", "از کلاینت سایت به برنامه (برای ترک آدرس سایت): `sub` برای هر شناسه‌ی کلاینت ساخته می‌شود، پس برنامه مقدارهای جدید می‌دهد. کلاینت سایت را روشن نگه دارید تا افراد یک بار با هر کدام وارد شوند، سپس آن را خاموش کنید."],
          ["Clients made before the policies keep `ANY_DALAN_ACCOUNT` and `ANY_SUPPORTED_METHOD`, so their logins work as before. A stronger policy takes effect at the next login, token step or refresh.", "کلاینت‌هایی که پیش از سیاست‌ها ساخته شده‌اند `ANY_DALAN_ACCOUNT` و `ANY_SUPPORTED_METHOD` را نگه می‌دارند، پس ورودشان مثل قبل کار می‌کند. سیاست قوی‌تر در ورود، مرحله‌ی token یا تازه‌سازی بعدی اعمال می‌شود."],
        ]),
      ],
    },
    {
      id: "faq", title: s("FAQ", "پرسش‌های متداول"), blocks: [
        t(s("FAQ", "پرسش‌های متداول"), [s("Question", "پرسش"), s("Answer", "پاسخ")], [
          [s("Does my app get the phone number?", "آیا برنامه‌ی من شماره‌ی تلفن را می‌گیرد؟"), s("Only with the `phone` scope, the client's phone switch and the person's tick", "فقط اگر دسترسی به شماره‌ی موبایل در کلاینت فعال باشد، برنامه `phone` را درخواست کند و کاربر اجازه دهد")],
          [s("Is `email_verified` a proof of how the person logged in?", "آیا `email_verified` نشان می‌دهد فرد چطور وارد شد؟"), s("It says the email was proven at some time. `amr` and `acr` say how this login was made", "خیر. این مقدار فقط نشان می‌دهد که ایمیل قبلاً تأیید شده است. روش ورود فعلی را در `amr` و `acr` ببینید")],
          [s("Does a verified phone prove who the person is?", "آیا تلفن تأییدشده ثابت می‌کند فرد کیست؟"), s("It only shows the person received the code. It cannot establish legal identity.", "فقط نشان می‌دهد فرد به کد دسترسی داشته است. هویت قانونی او را ثابت نمی‌کند.")],
          [s("Can two apps match their users?", "آیا دو برنامه می‌توانند کاربرانشان را تطبیق دهند؟"), s("`sub` differs per client, so they cannot by `sub`", "از طریق `sub` خیر، چون این شناسه برای هر کلاینت متفاوت است")],
          [s("Is the access token a JWT?", "آیا توکن دسترسی JWT است؟"), s("It is opaque: send it to UserInfo and read the answer", "خیر. محتوای آن برای برنامه قابل خواندن نیست. آن را به UserInfo بفرستید و پاسخ را بخوانید")],
          [s("Can a phone, desktop or command line app use it?", "آیا برنامه‌ی موبایل، دسکتاپ یا خط فرمان می‌تواند آن را به کار ببرد؟"), s("Yes: a public app, with a loopback callback (any port) or an https one", "بله: برنامه‌ی عمومی، با آدرس بازگشت loopback (هر پورت) یا https")],
          [s("How long does a login last in my app?", "کاربر تا چه مدت در برنامه‌ی من وارد می‌ماند؟"), s("As long as your own session. With `offline_access`, the default refresh lifetime is 30 days from login", "به اندازه‌ی نشست خودتان. با `offline_access` توکن‌های تازه‌سازی به‌طور پیش‌فرض تا ۳۰ روز پس از ورود کار می‌کنند")],
          [s("What does `prompt=none` do?", "`prompt=none` چه می‌کند؟"), s("Logs a person in only when no screen is needed; otherwise an error comes back at once", "ورود فقط در صورتی انجام می‌شود که نیازی به نمایش صفحه به کاربر نباشد. در غیر این صورت بلافاصله خطا دریافت می‌کنید")],
          [s("Where do I see who allowed my app?", "کجا ببینم چه کسانی به برنامه‌ی من اجازه دادند؟"), s("Each person sees and removes your app in Login and security; your app sees each `sub` at its login", "هر فرد برنامه‌ی شما را در «ورود و امنیت» می‌بیند و حذف می‌کند؛ برنامه‌ی شما هر `sub` را هنگام ورود می‌بیند")],
        ]),
      ],
    },
  ];
}

/** CLI-191: plain text of the sections (for a summary or a search); each code part keeps its back quotes. */
export function docsText(sections: DocSection[]): string {
  return sections.map(section => [section.title, ...section.blocks.flatMap(block =>
    block.kind === "p" ? [block.text] : block.kind === "list" || block.kind === "steps" ? block.items
      : block.kind === "code" ? [block.code] : block.kind === "table" ? [block.label, ...block.head, ...block.rows.flat()] : [])].join("\n")).join("\n\n");
}
