// Rules: CLI-157, CLI-161
// An app on the builder's own domain: the guide's address, the states and reasons in plain words, the three live parts and
// the slower and slower checks. The screens themselves are in tests/client-e2e/domain.spec.ts.
import assert from "node:assert/strict";
import { test } from "node:test";
import { ApiError, type Domain } from "../src/api.ts";
import { errorText } from "../src/app.ts";
import {
  checkParts, domainGuidePath, domainGuideQuery, firstWaitMs, maxWaitMs, pointerRecord, pointerText, problemText, slower, stateText, txtRecord,
} from "../src/domains.ts";
import { texts } from "../src/i18n.ts";
import { pageFor } from "../src/pages.ts";

const domain: Domain = {
  id: 7, host: "www.example.ir", site: "shop", owner_user_id: 3, state: "waiting", error: null, url: "https://www.example.ir",
  created_at: "2026-12-02T10:00:00Z", verified_at: null, last_checked_at: null,
  records: [
    { type: "CNAME", name: "www", full_name: "www.example.ir", value: "shop.dalans.ir" },
    { type: "TXT", name: "_dalan.www", full_name: "_dalan.www.example.ir", value: "dalan-abc" },
  ],
};

test("CLI-161 the domain guide has its own address, with the app and the domain", () => {
  assert.equal(pageFor("/guide/domain", true), "guideDomain");
  assert.equal(pageFor("/guide/domain", false), "guideDomain");
  assert.equal(domainGuidePath(), "/guide/domain");
  assert.equal(domainGuidePath("shop"), "/guide/domain?site=shop");
  assert.equal(domainGuidePath("shop", "www.example.ir"), "/guide/domain?site=shop&domain=www.example.ir");
  assert.deepEqual(domainGuideQuery("?site=Shop&domain=WWW.Example.IR."), { site: "shop", host: "www.example.ir" });
  assert.deepEqual(domainGuideQuery(""), { site: null, host: null });
});

test("CLI-157 each state and each reason has plain words in both languages", () => {
  for (const state of ["waiting", "active", "failed"] as const) {
    for (const lang of ["fa", "en"] as const) assert.ok(texts[lang][stateText(state)].length > 0);
  }
  for (const code of ["txt_missing", "txt_wrong", "points_missing", "points_other_site", "points_elsewhere", "dns_error"]) {
    const key = problemText(code);
    assert.ok(key, code);
    for (const lang of ["fa", "en"] as const) assert.ok(texts[lang][key].length > 10, `${lang} ${code}`);
  }
  assert.equal(problemText(null), null);
  assert.equal(problemText("something_new"), null);
});

test("CLI-157 the server's refusals have their own words", () => {
  const codes: [string, string][] = [["bad_domain", "badDomain"], ["dalan_domain", "dalanDomain"],
    ["domain_taken", "domainTaken"], ["domain_limit", "domainLimit"], ["domains_off", "domainsOff"], ["too_many_checks", "tooManyChecks"],
    ["domain_not_found", "domainNotFound"]];
  for (const [code, key] of codes) assert.equal(errorText(new ApiError(400, code)), key);
});

test("CLI-157 the records: the pointer (a CNAME, never an IP) and the TXT with the real token", () => {
  assert.equal(pointerRecord(domain)?.value, "shop.dalans.ir");
  assert.equal(txtRecord(domain)?.name, "_dalan.www");
  assert.equal(txtRecord(domain)?.value, "dalan-abc");
  assert.equal(pointerText(pointerRecord(domain)), "domainStepPointerCname");
  const main: Domain = { ...domain, host: "example.ir", records: [{ type: "CNAME", name: "@", full_name: "example.ir", value: "shop.dalans.ir" }, domain.records[1]!] };
  assert.equal(pointerText(pointerRecord(main)), "domainStepPointerMain");
  // m155: no guide text tells a builder to point a domain at an IP address of Dalan.
  for (const lang of ["fa", "en"] as const)
    for (const [key, text] of Object.entries(texts[lang]).filter(([key]) => /^(domain|guideDomain|problemPoints)/.test(key))) assert.doesNotMatch(text, /\bA record|رکورد A\b|\d+\.\d+\.\d+\.\d+/, `${lang} ${key}`);
});

test("CLI-161 each live part has its own state and the reason while it waits", () => {
  const txtOnly = checkParts({ txt: true, points: false, certificate: false, txt_error: null, points_error: "points_elsewhere" });
  assert.deepEqual(txtOnly.map(part => [part.key, part.done, part.problem]),
    [["txt", true, null], ["points", false, "problemPointsElsewhere"], ["certificate", false, null]]);
  const noCertificate = checkParts({ txt: true, points: true, certificate: false, txt_error: null, points_error: null });
  assert.deepEqual(noCertificate.map(part => part.done), [true, true, false]);
  assert.equal(noCertificate[2]?.problem, "problemCertificate");
  assert.ok(checkParts({ txt: true, points: true, certificate: true, txt_error: null, points_error: null }).every(part => part.done));
  assert.deepEqual(checkParts({ txt: false, points: false, certificate: false, txt_error: "txt_missing", points_error: "points_missing" })
    .map(part => part.problem), ["problemTxtMissing", "problemPointsMissing", null]);
});

test("CLI-161 the guide checks slower and slower, from 5 seconds to at most a minute", () => {
  assert.equal(firstWaitMs, 5_000);
  const waits = [firstWaitMs];
  while (waits.length < 12) waits.push(slower(waits.at(-1)!));
  assert.deepEqual(waits.slice(0, 4), [5_000, 7_500, 11_250, 16_875]);
  assert.equal(waits.at(-1), maxWaitMs);
  assert.ok(waits.every((wait, i) => i === 0 || wait >= waits[i - 1]!));
  // At most 10 checks a minute on the server (Sites:CustomDomainChecksPerMinute): the guide stays well under it.
  let at = 0;
  let inFirstMinute = 1;
  for (const wait of waits) if ((at += wait) < 60_000) inFirstMinute++;
  assert.ok(inFirstMinute <= 6, String(inFirstMinute));
});
