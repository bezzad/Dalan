// Rules: CLI-64, CLI-66, CLI-67
import assert from "node:assert/strict";
import { readFileSync } from "node:fs";
import { test } from "node:test";
import { stepStates, stepsDone } from "../src/steps.ts";
import { defaultSiteName } from "../src/appGuide.ts";
import { texts } from "../src/i18n.ts";

const source = (file: string) => readFileSync(new URL(file, import.meta.url), "utf8");

test("CLI-64 the stepper opens the first step not done, marks done steps and has Back and Next", () => {
  const view = source("../src/stepper.ts");
  assert.match(view, /stepStates\(isDone\(\)\)/);
  assert.match(view, /t\("stepDone"\)/);
  assert.match(view, /t\("stepNext"\)/);
  assert.match(view, /t\("stepBack"\)/);
  // Only the login guide is a stepper now; the bot and site guides are setup flows (CLI-111).
  const page = source("../src/public.ts");
  assert.match(page, /stepper\(\{ steps: loginGuideSteps/);
  assert.doesNotMatch(page, /stepper\(\{ steps: (guideSteps|siteGuideSteps)/);
});

test("CLI-66 a visitor of the site guide gets the log in line and no steps", () => {
  const page = source("../src/public.ts");
  const guest = page.slice(page.indexOf('case "guideSite"'));
  assert.ok(guest.indexOf("guideLoginFirst") < guest.indexOf("siteFlow("));
  assert.match(guest, /if \(!context\.user\)/);
  assert.match(guest, /context\.enter\(\)/);
  assert.match(texts.en.guideLoginFirst, /Log in first/);
  assert.ok(texts.fa.guideLoginFirst.length > 0);
});

test("CLI-64 the first step not done is the current one; steps before are done, after are todo", () => {
  assert.deepEqual(stepStates([true, false, true, false]), ["done", "current", "done", "todo"]);
  assert.deepEqual(stepStates([false, false]), ["current", "todo"]);
  assert.deepEqual(stepStates([true, true]), ["done", "done"]);
});

test("CLI-67 the default site name comes from the username, else the name, else mysite", () => {
  assert.equal(defaultSiteName({ username: "Sara_Rad", name: "Sara" }), "sararad");
  assert.equal(defaultSiteName({ username: null, name: "Sara Rad" }), "sararad");
  assert.equal(defaultSiteName({ username: null, name: "سارا" }), "mysite");
  assert.equal(defaultSiteName({ username: "9lives", name: "Shopper" }), "shopper");
  assert.equal(defaultSiteName({ username: "ab", name: "x" }), "mysite");
  assert.equal(defaultSiteName({ username: "a".repeat(40), name: "x" }), "a".repeat(20));
});

test("CLI-64 Next does not make a step done that the server knows is not done", () => {
  assert.deepEqual(stepsDone([true, false, false], [true, true, true]), [true, false, false]);
  // Steps beyond what the server knows are done only by Next (the login guide knows none).
  assert.deepEqual(stepsDone([], [true, false, true]), [true, false, true]);
});
