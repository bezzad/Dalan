// Rules: CLI-97, AUTH-41, AUTH-43, AUTH-57, AUTH-60, AUTH-69
import assert from "node:assert/strict";
import { readFileSync } from "node:fs";
import { test } from "node:test";
import { devicePageUrl } from "../src/siteLanguage.ts";
import { texts } from "../src/i18n.ts";
import { authorizeQuery, isSilent, stepParts, stepReason, consentItems, discoveryUrl, hostOf, loginAddresses, loginGuideSteps, loginSamples, loginSwitches, modeFor, passkeyCommands, proxySamples } from "../src/loginGuide.ts";
import { loginTarget, safeNext } from "../src/next.ts";
import { pageFor, type PublicNumbers } from "../src/pages.ts";

const numbers: PublicNumbers = { history_messages: 200, history_days: 30, access_log_days: 180, file_days: 30, update_expiry_seconds: 60,
  site_url: "https://example.ir", bot_api_url: "https://api.example.ir", contact_max_length: 2000, sites_domain: "sites.example.ir" };

test("CLI-97 /guide/login is a public page, in both languages, with both ways and this server's addresses", () => {
  assert.equal(pageFor("/guide/login", false), "guideLogin");
  assert.equal(pageFor("/guide/login", true), "guideLogin");
  for (const lang of ["fa", "en"] as const) {
    const steps = loginGuideSteps(lang, numbers);
    const all = JSON.stringify(steps);
    assert.ok(all.includes("dalan http 3000 --name shop --login"), `${lang}: way 1`);
    assert.ok(all.includes("X-Dalan-User") && all.includes("X-Dalan-Name"), `${lang}: the headers`);
    assert.ok(all.includes("https://example.ir/.well-known/openid-configuration"), `${lang}: discovery`);
    assert.ok(all.includes("https://shop.sites.example.ir/callback"), `${lang}: the site's own return address`);
    assert.ok(all.includes("PKCE"), `${lang}: PKCE`);
    for (const step of steps) assert.doesNotMatch(step.title, /\.$/, "a title has no full stop (CLI-44)");
  }
  assert.notDeepEqual(loginGuideSteps("fa", numbers).map(s => s.title), loginGuideSteps("en", numbers).map(s => s.title));
});

test("CLI-97 the samples are Node, Python, PHP and PocketBase, with this server and never a real secret", () => {
  const samples = loginSamples(loginAddresses(numbers));
  const names = samples.map(sample => sample.name).join(" ");
  for (const name of ["Node", "Python", "PHP", "PocketBase"]) assert.ok(names.includes(name), name);
  for (const sample of samples) {
    assert.ok(sample.code.includes("https://example.ir"), sample.name);
    assert.ok(sample.code.includes("shop"), `${sample.name} uses the neutral site name (CLI-67)`);
    assert.doesNotMatch(sample.code, /secret_[A-Za-z0-9]{8}|dalan_[A-Za-z0-9]/);
  }
  for (const sample of proxySamples()) assert.ok(sample.code.includes("X-Dalan-User") || sample.code.includes("X_DALAN_USER"), sample.name);
});

test("CLI-97 the card's discovery address is under the issuer", () => {
  assert.equal(discoveryUrl("https://dalanet.ir/"), "https://dalanet.ir/.well-known/openid-configuration");
  assert.equal(loginAddresses({ ...numbers, sites_domain: "" }).site, "https://shop.<sites domain>");
});

test("AUTH-41 the consent screen posts the query as the site sent it, and the login keeps it", () => {
  const search = "?response_type=code&client_id=shop&redirect_uri=https%3A%2F%2Fshop.dalans.ir%2Fcb&state=" + "s".repeat(43)
    + "&code_challenge=" + "c".repeat(43) + "&code_challenge_method=S256&scope=openid%20profile";
  assert.equal(authorizeQuery(search), search.slice(1));
  assert.equal(pageFor("/oauth/authorize", false), "login");
  assert.equal(pageFor("/oauth/authorize", true), "authorize");
  assert.equal(loginTarget("/oauth/authorize", search, null), "/oauth/authorize" + search);
  // The GitHub round trip keeps it too (CLI-63), and a foreign address is still refused.
  assert.equal(safeNext("/oauth/authorize" + search), "/oauth/authorize" + search);
  assert.equal(safeNext("//evil.example"), null);
  assert.equal(loginTarget("/", "?next=//evil.example", null), "/");
});

test("AUTH-43 the consent screen says what the site gets, never the phone", () => {
  assert.deepEqual(consentItems(["openid"]), ["consentId"]);
  assert.deepEqual(consentItems(["openid", "profile", "email"]), ["consentId", "consentName"]);
  // AUTH-62: offline_access is named on the consent screen.
  assert.deepEqual(consentItems(["openid", "offline_access"]), ["consentId", "consentOffline"]);
  assert.deepEqual(consentItems(["openid", "profile", "offline_access"]), ["consentId", "consentName", "consentOffline"]);
  assert.equal(hostOf("https://shop.dalans.ir"), "shop.dalans.ir");
});

// Rule: CLI-142
test("CLI-142 My apps opens the site's device page in a new tab, never makes a link itself", () => {
  assert.equal(devicePageUrl("https://vault.dalans.ir", "fa"), "https://vault.dalans.ir/.dalan/passkey/device?lang=fa");
  assert.equal(devicePageUrl("https://vault.dalans.ir/", "en"), "https://vault.dalans.ir/.dalan/passkey/device?lang=en");
  const page = readFileSync(new URL("../src/appPage.ts", import.meta.url), "utf8");
  assert.match(page, /window\.open\(devicePageUrl\(site\.url, app\.language\.current\), "_blank", "noopener"\)/);
  assert.doesNotMatch(page, /passkeyLink/);
  for (const lang of ["fa", "en"] as const) assert.ok(texts[lang].addDevice.length > 0 && texts[lang].addDeviceNote.length > 0, lang);
});

// Rule: CLI-139
test("CLI-139 the passkey switch and the Dalan login switch turn each other off", () => {
  assert.deepEqual(loginSwitches("passkey"), { dalan: false, passkey: true });
  assert.deepEqual(loginSwitches("dalan"), { dalan: true, passkey: false });
  assert.deepEqual(loginSwitches(undefined), { dalan: false, passkey: false });
  assert.equal(modeFor("passkey", true), "passkey");
  assert.equal(modeFor("dalan", true), "dalan");
  assert.equal(modeFor("passkey", false), "off");
  assert.match(passkeyCommands("vault"), /dalan passkey link vault/);
  for (const lang of ["fa", "en"] as const) {
    const all = JSON.stringify(loginGuideSteps(lang, numbers));
    assert.ok(all.includes("dalan passkey on shop --fresh /admin"), `${lang}: the passkey way`);
    assert.ok(all.includes("sendPasskeyLink"), `${lang}: the bot's way`);
  }
});

test("AUTH-60 each step has its channel, its reason and its text in both languages", () => {
  assert.deepEqual(stepParts("add_email"), { channel: "email", adds: true });
  assert.deepEqual(stepParts("prove_phone"), { channel: "phone", adds: false });
  assert.equal(stepReason("account", ["add_email"]), "stepNeedsEmail");
  assert.equal(stepReason("account", ["add_phone"]), "stepNeedsPhone");
  assert.equal(stepReason("account", ["prove_email", "add_phone"]), "stepNeedsEither");
  assert.equal(stepReason("method", ["prove_email"]), "stepProveEmail");
  assert.equal(stepReason("method", ["prove_phone"]), "stepProvePhone");
  assert.equal(stepReason("method", ["prove_email", "prove_phone"]), "stepProveEither");
  const keys = ["stepTitle", "stepNeedsEmail", "stepNeedsPhone", "stepNeedsEither", "stepProveEmail", "stepProvePhone", "stepProveEither",
    "stepCancel", "stepContactInUse", "stepLoginTitle"] as const;
  for (const key of keys) {
    assert.ok(texts.fa[key].length > 0 && texts.en[key].length > 0, key);
    assert.notEqual(texts.fa[key], texts.en[key]);
  }
});

test("AUTH-69 prompt=none is read from the query", () => {
  assert.equal(isSilent("client_id=shop&prompt=none"), true);
  assert.equal(isSilent("client_id=shop&prompt=login"), false);
  assert.equal(isSilent("client_id=shop"), false);
});
