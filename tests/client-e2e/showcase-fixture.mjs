// The showcase as the server gives it (ADM-36, ADM-39 to ADM-42): the three entries of the migrations, and made-up bots.
import { readFileSync } from "node:fs";
import { join } from "node:path";
import { fileURLToPath } from "node:url";

const start = fileURLToPath(new URL("../../src/Admin/Dalan.Admin/Showcase/Start/", import.meta.url));
const read = name => JSON.parse(readFileSync(join(start, name), "utf8"));
const entries = read("showcase.json");
const english = read("showcase-en.json");

export const showcaseEntries = entries.map((entry, at) => {
  const en = english.find(each => each.address === entry.address);
  const picture = lang => `/api/public/showcase/${at + 1}/picture?v=${en ? `2&lang=${lang}` : 1}`;
  return {
    id: at + 1, kind: entry.kind, address: entry.address, pictures: en ? ["fa", "en"] : ["both"],
    fa: { ...entry.fa, picture: picture("fa") }, en: { ...entry.en, alt: en?.alt ?? entry.en.alt, picture: picture("en") },
  };
});

/** The bytes and type of a picture by its public address, or null. A bot's showcase picture is Dalan's own icon. */
export function showcasePicture(path, lang) {
  if (/^\/api\/showcase\/\d+\/picture$/.test(path))
    return { type: "image/png", bytes: readFileSync(new URL(`../../client/public/icons/icon-${lang === "en" ? 192 : 512}.png`, import.meta.url)) };
  const id = /^\/api\/public\/showcase\/(\d+)\/picture$/.exec(path)?.[1];
  const entry = id && entries[Number(id) - 1];
  if (!entry) return null;
  const en = lang === "en" && english.find(each => each.address === entry.address);
  return { type: "image/webp", bytes: readFileSync(join(start, (en || entry).picture)) };
}

/** A bot; `pictures` are the showcase pictures it has (ADM-42). */
const bot = (id, username, name, description, category, suspended = false, pictures = []) => {
  const shown = (lang, alt) => pictures.length ? { picture: `/api/showcase/${id}/picture?v=1${pictures[0] === "both" ? "" : `&lang=${lang}`}`, alt } : null;
  return { id, username, name, description, category, icon_version: 0, suspended, pictures, fa: shown("fa", "تصویر بات"), en: shown("en", "The bot's picture") };
};

/** GET /api/admin/showcase/listed */
export const showcaseListed = {
  entries: showcaseEntries,
  bots: [
    bot(41, "weatherbot", "Weather", "The weather of your city", "tools"),
    bot(42, "wordgamebot", "Word game", "A new word each day", "games", true),
    bot(43, "newsbot", "News", "Short news twice a day", "news", false, ["fa", "en"]),
  ],
  own_bots: [bot(44, "pricesbot", "Prices", "", "")],
  categories: ["games", "tools", "news", "other"],
  limits: { name: 64, text: 300, picture_kb: 500 },
};
