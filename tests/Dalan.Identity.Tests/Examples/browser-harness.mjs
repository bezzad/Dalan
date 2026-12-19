// CLI-191: runs the browser example (client/examples/sign-in-with-dalan/browser/app.js) in Node, with the two browser
// objects it uses that Node lacks: sessionStorage and location. fetch, crypto.subtle, btoa and atob are Node's own, as in
// a browser. Usage: node browser-harness.mjs <app.js> <config JSON>. It prints "AUTHORIZE <address>", reads the address
// the browser came back to from stdin, then prints "CLAIMS <JSON>" or "ERROR <message>".
import { createInterface } from "node:readline";
import { pathToFileURL } from "node:url";

const [appFile, configJson] = process.argv.slice(2);
const config = JSON.parse(configJson);
// Node does not enforce CORS. Send the browser origin and require the same access on the real responses.
const origin = new URL(config.redirectUri).origin;
const send = globalThis.fetch;
globalThis.fetch = async (url, init = {}) => {
  const headers = new Headers(init.headers);
  if (headers.has("Authorization") || init.body?.has("client_secret")) throw new Error("Unexpected browser credentials");
  headers.set("Origin", origin);
  const response = await send(url, { ...init, headers });
  const allowed = init.method === "POST" ? origin : "*";
  if (response.headers.get("Access-Control-Allow-Origin") !== allowed) throw new Error("Missing CORS permission");
  return response;
};
const items = new Map();
const storage = {
  getItem: key => items.get(key) ?? null,
  setItem: (key, value) => items.set(key, String(value)),
  removeItem: key => items.delete(key),
};
let assigned;
const place = { href: config.redirectUri, assign: address => { assigned = address; } };
Object.defineProperty(globalThis, "sessionStorage", { value: storage, configurable: true });
Object.defineProperty(globalThis, "location", { value: place, configurable: true });

try {
  const { login, finish } = await import(pathToFileURL(appFile).href);
  await login(config);
  console.log(`AUTHORIZE ${assigned}`);
  const lines = createInterface({ input: process.stdin });
  const back = await new Promise(resolve => lines.once("line", resolve));
  lines.close();
  place.href = back;
  console.log(`CLAIMS ${JSON.stringify(await finish(config))}`);
} catch (failure) {
  console.log(`ERROR ${failure.message}`);
  process.exitCode = 1;
}
