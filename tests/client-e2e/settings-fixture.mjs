// CLI-83: GET /api/admin/settings as the server answers it, from the real settings.json (ADM-19) and appsettings.json, so the
// page is tested with every real setting. The three changed values are demo data. A save answers the entry and keeps nothing.
import { readFileSync } from "node:fs";

const read = path => JSON.parse(readFileSync(new URL(path, import.meta.url), "utf8"));
const descriptions = read("../../src/Admin/Dalan.Admin/Settings/settings.json");
const file = read("../../src/Dalan.Host/appsettings.json");
const demo = { "Admin:AccessLogRetentionDays": "365", "Identity:NationalIdCheck": "true", "Identity:SmsWaitSeconds": "90" };

const entry = (key, value) => {
  const start = String(key.split(":").reduce((part, name) => part[name], file));
  const kind = /^\d+$/.test(start) ? "number" : /^(true|false)$/.test(start) ? "switch" : "text";
  return { control: null, options: null, min: null, max: null, ...descriptions[key], key, value: value ?? start, start, default: start, changed: (value ?? start) !== start, kind };
};

export const adminSettings = () => ({ settings: Object.keys(descriptions).sort().map(key => entry(key, demo[key])) });

/** PUT (a value) and DELETE (null) of one setting. */
export const savedSetting = (key, value) => descriptions[key] ? entry(key, value ?? undefined) : null;
