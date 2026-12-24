// CLI-97: "Login with Dalan" for builders: the guide at /guide/login, the samples, and the small rules of the My apps card and
// the consent screen. Pure texts and logic, so tests run without a browser. Addresses come from the public settings (rule 4).
import { passkeyLinkCommand } from "./appGuide.ts";
import type { GuideStep, Sample } from "./guide.ts";
import type { Lang, PublicNumbers } from "./pages.ts";

/** CLI-97: the addresses a site needs. `site` is the example site's own address. */
export interface LoginAddresses { issuer: string; discovery: string; site: string; callback: string }

/** The example site of the guide is always `shop` (CLI-67). */
export function loginAddresses(numbers: PublicNumbers, name = "shop"): LoginAddresses {
  const issuer = numbers.site_url.replace(/\/+$/, "");
  const domain = numbers.sites_domain || "<sites domain>";
  // The sites use the scheme of Dalan's own address. No address is written whole here: the built client names no host (CLI-03).
  const scheme = /^[a-z]+:/i.exec(issuer)?.[0] ?? "https:";
  const site = `${scheme}//${name}.${domain}`;
  return { issuer, discovery: `${issuer}/.well-known/openid-configuration`, site, callback: `${site}/callback` };
}

/** CLI-97: the discovery address of this server, for the My apps card. */
export function discoveryUrl(siteUrl: string): string {
  return `${siteUrl.replace(/\/+$/, "")}/.well-known/openid-configuration`;
}

/** CLI-97: short samples of the OpenID Connect way, each with this server's addresses. The secret stays a placeholder. */
export function loginSamples(a: LoginAddresses): Sample[] {
  return [
    { name: "Node (openid-client)", code: `import * as client from "openid-client";

const config = await client.discovery(new URL("${a.issuer}"), "shop", process.env.DALAN_CLIENT_SECRET);

// Login: save verifier, state and nonce in the visitor's session, then redirect.
const verifier = client.randomPKCECodeVerifier();
const state = client.randomState();
const nonce = client.randomNonce();
const url = client.buildAuthorizationUrl(config, {
  redirect_uri: "${a.callback}", scope: "openid profile",
  code_challenge: await client.calculatePKCECodeChallenge(verifier), code_challenge_method: "S256", state, nonce,
});

// Callback: retrieve and delete that session entry. Use the full return URL.
const tokens = await client.authorizationCodeGrant(config, new URL(req.url, "${a.site}"),
  { pkceCodeVerifier: verifier, expectedState: state, expectedNonce: nonce });
const user = tokens.claims(); // user.sub, user.name` },
    { name: "Python (Authlib)", code: `import os
from flask import redirect, session
from authlib.integrations.flask_client import OAuth

oauth = OAuth(app)
oauth.register("dalan", client_id="shop", client_secret=os.environ["DALAN_CLIENT_SECRET"],
               server_metadata_url="${a.discovery}",
               client_kwargs={"scope": "openid profile", "code_challenge_method": "S256"})

@app.route("/login")
def login():
    return oauth.dalan.authorize_redirect("${a.callback}")

@app.route("/callback")
def callback():
    user = oauth.dalan.authorize_access_token()["userinfo"]  # user["sub"], user["name"]
    session["user"] = user["sub"]
    return redirect("/")` },
    { name: "PHP (jumbojett/openid-connect-php)", code: `use Jumbojett\\OpenIDConnectClient;

$oidc = new OpenIDConnectClient("${a.issuer}", "shop", getenv("DALAN_CLIENT_SECRET"));
$oidc->setRedirectURL("${a.callback}");
$oidc->addScope(["openid", "profile"]);
$oidc->setCodeChallengeMethod("S256");
$oidc->authenticate();            // goes to Dalan, and back here with the code
$_SESSION["user"] = $oidc->requestUserInfo("sub");` },
    { name: "PocketBase", code: `Auth collection > OAuth2 > OpenID Connect (oidc):
  Client ID       shop
  Client secret   <the secret from My apps>
  Display name    Dalan
  Auth URL        ${a.issuer}/oauth/authorize
  Token URL       ${a.issuer}/oauth/token
  User info URL   ${a.issuer}/oauth/userinfo
  PKCE            on
Redirect URL to give: ${a.site}/api/oauth2-redirect` },
    { name: "curl (by hand)", code: `# 1. Send the visitor to:
${a.issuer}/oauth/authorize?response_type=code&client_id=shop&redirect_uri=${encodeURIComponent(a.callback)}&scope=openid%20profile&state=<random>&code_challenge=<S256 of verifier>&code_challenge_method=S256
# 2. Back at ${a.callback}?code=...&state=... swap the code:
curl -u shop:$DALAN_CLIENT_SECRET ${a.issuer}/oauth/token \\
  -d grant_type=authorization_code -d code=<code> -d code_verifier=<verifier> \\
  -d redirect_uri=${a.callback}` },
  ];
}

/** CLI-97: what the site's own app reads when the proxy does the login (SITE-26). */
export function proxySamples(): Sample[] {
  return [
    { name: "Node (Express)", code: `app.get("/", (req, res) => {
  const user = req.get("X-Dalan-User");                         // this site's id of the user
  const name = decodeURIComponent(req.get("X-Dalan-Name") ?? "");
  res.send(\`Hello \${name}\`);
});` },
    { name: "Python (Flask)", code: `from urllib.parse import unquote

@app.route("/")
def home():
    user = request.headers["X-Dalan-User"]
    name = unquote(request.headers.get("X-Dalan-Name", ""))
    return f"Hello {name}"` },
    { name: "PHP", code: `$user = $_SERVER["HTTP_X_DALAN_USER"];
$name = rawurldecode($_SERVER["HTTP_X_DALAN_NAME"] ?? "");
echo "Hello " . htmlspecialchars($name);` },
  ];
}

/** CLI-97: the guide at /guide/login: way 1 (the proxy, no code) and way 2 (OpenID Connect), step by step. */
export function loginGuideSteps(lang: Lang, numbers: PublicNumbers): GuideStep[] {
  const a = loginAddresses(numbers);
  const localTests = ["http:", "", "localhost:<port>/..."].join("/");
  const facts = `issuer          ${a.issuer}
discovery       ${a.discovery}
client_id       shop
client_secret   <from My apps>
redirect_uri    ${a.callback}   (or ${localTests} for tests)
scope           openid profile   (+ email)
PKCE            S256, required`;
  const run = "dalan http 3000 --name shop --login";
  const passkey = passkeyCommands("shop");
  return lang === "fa" ? [
    { title: "روش ورود را انتخاب کنید", text: "برای برنامه‌ی مستقل، در «برنامه‌های من» یک برنامه‌ی ورود بسازید و بخش «شروع سریع» را بخوانید. برای سایتی روی دالان، مانند shop، یکی از دو راه زیر را انتخاب کنید. اگر برنامه‌ی شما خودش ورود کاربران را مدیریت می‌کند، گزینه‌ی راه اول را خاموش بگذارید." },
    { title: "راه ۱: یک گزینه را روشن کنید، بدون کد", text: `ساده‌ترین راه: در «برنامه‌های من» گزینه‌ی «بازدیدکنندگان اول وارد دالان شوند» را برای سایت روشن کنید، یا برنامه‌ی رابط را با --login اجرا کنید. بازدیدکننده‌ای که وارد نشده است، به صفحه‌ی ورود دالان می‌رود و بعد به همان صفحه‌ی ${a.site} برمی‌گردد.`, code: run },
    { title: "کاربر را در برنامه‌ی خود بخوانید", text: "هر درخواست با دو سرآیند به برنامه‌ی شما می‌رسد. X-Dalan-User شناسه‌ی اختصاصی کاربر برای این سایت و X-Dalan-Name نام کاربر با کدگذاری درصدی UTF-8 است. بازدیدکننده نمی‌تواند این سرآیندها را خودش بفرستد. برای خروج، مسیر /.dalan/logout را روی همان سایت باز کنید.", samples: proxySamples() },
    { title: "فقط خودتان، با کلید عبور", text: "برای محافظت از صفحه‌ی مدیریت، داشبورد خانه یا ابزار خصوصی، در «برنامه‌های من» گزینه‌ی «فقط خودم، با کلید عبور» را فعال کنید یا دستور زیر را اجرا کنید. از این پس هیچ درخواستی، حتی WebSocket، بدون کلید عبور شما به برنامه نمی‌رسد. برای ساخت اولین کلید، سایت را باز کنید و در صورت درخواست وارد دالان شوید. گزینه‌ی «افزودن کلید عبور برای این دستگاه» فقط برای صاحب سایت نمایش داده می‌شود و باید در چند دقیقه‌ی اخیر وارد شده باشید. راه دیگر، استفاده از پیوند یک‌بارمصرف دستور link یا متد sendPasskeyLink بات خودتان است. این پیوند فقط چند دقیقه اعتبار دارد. در ورودهای بعدی پنجره‌ی کلید عبور خودکار باز می‌شود. سیستم‌عامل کلید را ذخیره می‌کند (در آیفون و مک با iCloud Keychain و در اندروید با Google). با اضافه شدن هر کلید جدید، اعلانی دریافت می‌کنید. پس از ساخت اولین کلید، ورود به حساب دالان برای افزودن دستگاه کافی نیست. روی دستگاهی که کلید عبور دارد، در «برنامه‌های من» گزینه‌ی «افزودن دستگاه» را بزنید و کد QR را با دستگاه جدید اسکن کنید. همچنین می‌توانید دستور link را با رمز sudo روی کامپیوترتان اجرا کنید. یک کلید عبور همه‌ی سایت‌های شما را باز می‌کند. با گزینه‌ی --fresh، پس از چند دقیقه برای دسترسی به مسیرهای حساس باید دوباره کلید عبور را تأیید کنید. اگر گوشی را گم کردید، دستور reset همه‌ی کلیدها را حذف می‌کند، همه‌ی نشست‌ها را می‌بندد و پیوند جدیدی می‌دهد.", code: passkey },
    { title: "راه ۲: OpenID Connect را روشن کنید", text: "اگر خودتان ورود را در برنامه می‌سازید، در «برنامه‌های من» گزینه‌ی «ورود با دالان» را برای سایت روشن کنید. شناسه‌ی کلاینت نام سایت است. رمز کلاینت فقط یک بار نمایش داده می‌شود؛ آن را کپی کنید و بیرون از کد نگه دارید. «رمز جدید» رمز قبلی را بلافاصله از کار می‌اندازد." },
    { title: "این مقدارها را در کتابخانه‌ی خود بگذارید", text: "از کتابخانه‌ی OpenID Connect با پشتیبانی از PKCE S256 استفاده کنید. آدرس‌های بازگشت مجاز را در صفحه‌ی برنامه ببینید.", code: facts },
    { title: "نمونه‌ی کد", text: "کتابخانه‌ی خود را انتخاب کنید:", samples: loginSamples(a) },
    { title: "حریم خصوصی کاربر", text: "برای دریافت شماره‌ی موبایل، این دسترسی را در «قوانین ورود» برنامه یا با PUT /api/oauth/clients/<site>/phone و بدنه‌ی {\"phone_allowed\":true} فعال کنید. برنامه باید دسترسی phone را درخواست کند و کاربر هم آن را بپذیرد. شناسه‌ی کاربر (sub) برای هر سایت متفاوت است. برای دریافت ایمیل هم درخواست دسترسی email و رضایت کاربر لازم است. کاربر می‌تواند دسترسی سایت‌ها را در «ورود و امنیت» ببیند و لغو کند." },
    { title: "اگر کار نکرد", text: "خطای error=access_denied یعنی کاربر اجازه‌ی ورود نداده است. برای error=invalid_request توضیح خطا و تنظیمات PKCE را بررسی کنید. دالان آدرس بازگشت نامعتبر را در همان صفحه‌ی ورود رد می‌کند. در مرحله‌ی دریافت توکن، پاسخ 401 invalid_client یعنی شناسه یا رمز کلاینت نادرست است. پاسخ 400 invalid_grant یعنی کد یا verifier نادرست است یا کد قبلاً استفاده شده است. برای دریافت توکن تازه‌سازی (refresh)، دسترسی offline_access را هم درخواست کنید. هر توکن تازه‌سازی یک‌بارمصرف است و در پاسخ، توکن جدیدی دریافت می‌کنید. اگر هنگام تازه‌سازی پاسخ 400 invalid_grant دریافت کردید، کاربر باید دوباره وارد شود." },
  ] : [
    { title: "Choose how to sign in", text: "For an independent app, register a login app in My apps and follow Quick start. For a Dalan site like shop, choose one of the two options below. Leave the first switch off if your app handles login." },
    { title: "Way 1: turn on one switch, no code", text: `The easy way: in "My apps" turn on "Visitors log in with Dalan first" for the site, or run the Dalan program with --login. A visitor who is not logged in goes to Dalan's login, then back to the same page of ${a.site}.`, code: run },
    { title: "Read the user in your app", text: "Each request reaches your app with two headers: X-Dalan-User (the user's id, only for this site) and X-Dalan-Name (the name, percent-encoded UTF-8). A visitor cannot send these headers themselves. Log out: /.dalan/logout on the same site.", samples: proxySamples() },
    { title: "Only you, with your passkey", text: "For an admin page, a home dashboard or a private tool: turn on \"Only me, with my passkey\" in \"My apps\", or run the command below. Then no request (WebSocket too) reaches your app without your passkey. The first passkey: open the site and log in to Dalan when it asks (only the owner, with a login of the last few minutes); then \"Add a passkey for this device\" comes up. Or, in a terminal, the one-time link of the link command (or the sendPasskeyLink method of your own bot), which works for a few minutes. Next time the passkey window opens by itself, with no tap on \"Log in\". The system window saves it (iCloud Keychain on iPhone and Mac, Google on Android), and you get a notice for every new passkey. Once you have a passkey, a new device comes only from a device that has it: \"Add a device\" in \"My apps\" shows a QR; or the link command on your own computer, which asks for the sudo password. A Dalan login no longer adds a passkey. One passkey opens all your sites. With --fresh, sensitive paths ask for the passkey again after a few minutes. Lost your phone? reset removes every passkey, logs everyone out and prints a new link.", code: passkey },
    { title: "Way 2: turn on OpenID Connect", text: "If your app does the login itself, turn on \"Login with Dalan\" for the site in \"My apps\". The client id is the site name. The client secret is shown only once: copy it and keep it outside your code. \"New secret\" stops the old one at once." },
    { title: "Put these values in your library", text: "Use an OpenID Connect library with PKCE S256. Check the allowed callback URLs on the app page.", code: facts },
    { title: "Code samples", text: "Pick your library:", samples: loginSamples(a) },
    { title: "The user's privacy", text: "The phone number comes only when you turn it on for the site (on the app's page, \"Login rules\"; or PUT /api/oauth/clients/<site>/phone with {\"phone_allowed\":true}), ask for phone, and the user ticks it. The user id (sub) is different for each site. The email comes only when you ask for email and the user ticks it. The user sees and removes the sites they allowed in \"Login and security\"." },
    { title: "If it does not work", text: "error=access_denied means the user said no; for error=invalid_request check the description and PKCE settings. A wrong return address is refused on Dalan's own page. A 401 invalid_client from the token step means the client id or the secret is wrong; a 400 invalid_grant means the code or the verifier is wrong, or the code was used. For a refresh token, ask for offline_access too; each refresh token works once and the answer has the new one. A 400 invalid_grant on a refresh means the user must log in again." },
  ];
}

/** CLI-139: the passkey commands of the guide and of the My apps card. */
export function passkeyCommands(site: string): string {
  return `dalan passkey on ${site} --fresh /admin
${passkeyLinkCommand} ${site}
dalan passkey list
dalan passkey reset`;
}

/** SITE-29: how a site asks its visitors to log in. */
export type LoginMode = "off" | "dalan" | "passkey";

/** CLI-139: what the two switches of a site's card show. They turn each other off, so at most one is on. */
export function loginSwitches(mode: LoginMode | undefined): { dalan: boolean; passkey: boolean } {
  return { dalan: mode === "dalan", passkey: mode === "passkey" };
}

/** CLI-139: the mode one switch asks for. Turning a switch on replaces the other one's mode; off is no login. */
export function modeFor(which: "dalan" | "passkey", on: boolean): LoginMode {
  return on ? which : "off";
}

/** AUTH-41: the query of /oauth/authorize as the site sent it, for the consent screen to post. */
export function authorizeQuery(search: string): string {
  return search.startsWith("?") ? search.slice(1) : search;
}

/** AUTH-69: `prompt=none`: the app asks for no screen at all, so a visitor is sent back at once. */
export function isSilent(query: string): boolean {
  return (new URLSearchParams(query).get("prompt") ?? "").split(" ").includes("none");
}

/** AUTH-60: the channel of a step (email or phone) and whether it adds a contact or proves the account's own one. */
export function stepParts(kind: "add_email" | "add_phone" | "prove_email" | "prove_phone"): { channel: "email" | "phone"; adds: boolean } {
  return { channel: kind.endsWith("email") ? "email" : "phone", adds: kind.startsWith("add_") };
}

/** AUTH-60: the sentence that says why the app needs the step, as a text key. */
export function stepReason(reason: "account" | "method", choices: readonly string[]):
  "stepNeedsEmail" | "stepNeedsPhone" | "stepNeedsEither" | "stepProveEmail" | "stepProvePhone" | "stepProveEither" {
  const either = choices.length > 1;
  const email = choices[0]?.endsWith("email") ?? false;
  if (reason === "account") return either ? "stepNeedsEither" : email ? "stepNeedsEmail" : "stepNeedsPhone";
  return either ? "stepProveEither" : email ? "stepProveEmail" : "stepProvePhone";
}

/** AUTH-43: what the site gets, as text keys of the consent screen: always the site's own id, the name with `profile`. */
export function consentItems(scopes: readonly string[]): ("consentId" | "consentName" | "consentOffline")[] {
  // AUTH-62: offline_access gives the app a refresh token, so the person is told.
  return [
    "consentId",
    ...(scopes.includes("profile") ? ["consentName" as const] : []),
    ...(scopes.includes("offline_access") ? ["consentOffline" as const] : []),
  ];
}

/** The host of a site address, for the consent screen ("shop.dalans.ir"). */
export function hostOf(url: string): string {
  try {
    return new URL(url).host;
  } catch {
    return url;
  }
}
