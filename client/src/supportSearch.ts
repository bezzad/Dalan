import type { TextKey } from "./i18n.ts";

type Guide = { path: string; title: TextKey; next: TextKey; terms: readonly string[] };
const guides: Guide[] = [
  { path: "/guide/bot", title: "supportBotGuide", next: "supportBotNext", terms: ["bot", "telegram", "بات", "ربات", "تلگرام"] },
  { path: "/guide/site", title: "supportSiteGuide", next: "supportSiteNext", terms: ["site", "app", "publish", "deploy", "سایت", "برنامه", "انتشار"] },
  { path: "/guide/login", title: "supportLoginGuide", next: "supportLoginNext", terms: ["login", "sign in", "account", "ورود", "حساب"] },
  { path: "/guide/domain", title: "supportDomainGuide", next: "supportDomainNext", terms: ["domain", "dns", "دامنه"] },
  { path: "/guide/console", title: "supportConsoleGuide", next: "supportConsoleNext", terms: ["console", "terminal", "کنسول", "ترمینال"] },
];

function normalize(text: string): string {
  return text.toLowerCase().replaceAll("ي", "ی").replaceAll("ك", "ک").replaceAll("\u200c", " ");
}

export function supportGuides(question: string, path: string): Guide[] {
  const query = normalize(question.trim());
  if (query) return guides.filter(guide => guide.terms.some(term => query.includes(term)));
  const current = guides.find(guide => path === guide.path);
  return current ? [current] : guides.slice(0, 2);
}

const common = new Set([
  "how", "what", "does", "the", "can", "with", "and", "for", "you", "this", "that", "would",
  "چطور", "چگونه", "برای", "کنم", "شود", "شده", "آیا", "است", "میشه", "میتونم", "کدام",
]);

export function supportFaq<T extends { question: string }>(question: string, items: T[]): T[] {
  const words = (normalize(question).match(/[\p{L}\p{N}]{3,}/gu) ?? []).filter(word => !common.has(word));
  return items.filter(item => {
    const title = normalize(item.question);
    return words.some(word => title.includes(word));
  }).slice(0, 2);
}
