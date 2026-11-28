// Rules: CLI-23, CLI-84
import assert from "node:assert/strict";
import { readFileSync } from "node:fs";
import { test } from "node:test";
import { texts } from "../src/i18n.ts";
import { builderView } from "../src/panels.ts";

const source = (file: string) => readFileSync(new URL(file, import.meta.url), "utf8");

test("CLI-84 a refused user sees why", () => {
  assert.equal(builderView({ builder: "refused", admin: false, has_phone: true }), "refused");
  assert.equal(builderView({ builder: "refused", admin: false, has_phone: false }), "phone");
  // CLI-23: no request any more, on My bots (and My apps, which shows the same step).
  for (const file of ["../src/builder.ts"]) {
    assert.match(source(file), /t\("builderRefused"\)/, file);
    assert.doesNotMatch(source(file), /askBuilder|builderWaiting/, file);
  }
  assert.doesNotMatch(texts.en.builderRefused, /ask again/);
});

test("CLI-84 the admin screen says refused and can approve", () => {
  const admin = source("../src/admin.ts");
  // CLI-93: the builder state is a cell of the users table and a line of the user's page.
  assert.match(source("../src/adminTables.ts"), /user\.builder === "refused" \? "refused"/);
  assert.match(admin, /user\.builder === "refused" \? \[action\("approve"/);
  for (const key of ["refused", "builderRefused"] as const) assert.notEqual(texts.fa[key], texts.en[key], key);
});

test("CLI-23 no phone: My bots and My apps say to verify the mobile, with its button to Profile", () => {
  const bots = source("../src/builder.ts");
  assert.match(bots, /view === "phone"/);
  assert.match(bots, /t\("phoneRequired"\)/);
  assert.match(bots, /t\("verifyPhone"\)/);
  assert.match(bots, /app\.go\("\/account\/profile"\)/);
  assert.match(bots, /export function builderStep/);
  assert.match(source("../src/apps.ts"), /builderView\(app\.user\) !== "bots"\) \{\n\s*body\.append\(builderStep\(app\)\)/);
});

test("CLI-23 no Builder page: Identity:AutoBuilder off gives the closed note on My bots, with no button", () => {
  assert.match(source("../src/builder.ts"), /view === "closed" \? t\("builderClosed"\)/);
  assert.match(source("../src/settings/building.ts"), /agentsPart\(app\)/);
  assert.doesNotMatch(source("../src/settings/building.ts"), /builderView/);
  // The note on the card says what building needs now (AUTH-39), not an admin approval.
  assert.match(texts.en.buildingNote, /verified mobile/);
  assert.doesNotMatch(texts.en.buildingNote, /approve/);
  for (const key of ["builderClosed", "phoneRequired", "verifyPhone", "buildingNote"] as const)
    assert.notEqual(texts.fa[key], texts.en[key], key);
});
