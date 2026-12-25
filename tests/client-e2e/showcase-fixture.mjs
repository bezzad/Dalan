// The showcase as the server gives it (ADM-36, ADM-39, ADM-40): the three entries of the migration, and made-up bots.
import { readFileSync } from "node:fs";
import { join } from "node:path";
import { fileURLToPath } from "node:url";

const start = fileURLToPath(new URL("../../src/Admin/Dalan.Admin/Showcase/Start/", import.meta.url));

export const showcaseEntries = JSON.parse(readFileSync(join(start, "showcase.json"), "utf8")).map((entry, at) => ({
  id: at + 1, kind: entry.kind, address: entry.address, picture: `/api/public/showcase/${at + 1}/picture?v=1`, fa: entry.fa, en: entry.en,
}));

/** The bytes of a picture by its public address, or null. */
export function showcasePicture(path) {
  const id = /^\/api\/public\/showcase\/(\d+)\/picture$/.exec(path)?.[1];
  const entry = id && JSON.parse(readFileSync(join(start, "showcase.json"), "utf8"))[Number(id) - 1];
  return entry ? readFileSync(join(start, entry.picture)) : null;
}

const bot = (id, username, name, description, category, suspended = false) =>
  ({ id, username, name, description, category, icon_version: 0, suspended });

/** GET /api/admin/showcase/listed */
export const showcaseListed = {
  entries: showcaseEntries,
  bots: [
    bot(41, "weatherbot", "Weather", "The weather of your city", "tools"),
    bot(42, "wordgamebot", "Word game", "A new word each day", "games", true),
    bot(43, "newsbot", "News", "Short news twice a day", "news"),
  ],
  own_bots: [bot(44, "pricesbot", "Prices", "", "")],
  categories: ["games", "tools", "news", "other"],
  limits: { name: 64, text: 300, picture_kb: 500 },
};
