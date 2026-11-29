// CLI-130: a failed call says what failed. Only a call that got no answer talks about the connection.
import { test } from "node:test";
import assert from "node:assert/strict";
import { errorText } from "../src/app.ts";
import { ApiError } from "../src/api.ts";
import { texts } from "../src/i18n.ts";

test("CLI-130 no answer is the connection; an answer with an unknown code is the server", () => {
  assert.equal(errorText(new TypeError("Failed to fetch")), "failed");
  assert.equal(errorText(new ApiError(500, "")), "serverFailed");
  assert.equal(errorText(new ApiError(502, "")), "serverFailed");
  assert.equal(errorText(new ApiError(409, "something_new")), "serverFailed");
  assert.match(texts.en.serverFailed, /server/);
  assert.doesNotMatch(texts.en.serverFailed, /connection/);
});

test("CLI-130 backup_not_ready tells the admin to run install.sh again (ADM-21)", () => {
  assert.equal(errorText(new ApiError(503, "backup_not_ready")), "backupNotReady");
  assert.match(texts.en.backupNotReady, /install\.sh/);
  assert.match(texts.fa.backupNotReady, /install\.sh/);
});
