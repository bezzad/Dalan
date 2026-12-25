import type { Lang } from "../i18n.ts";

/** CLI-207: every unit of settings.json (ADM-19) in Persian. English keeps the word, which the server sends. */
export const persianUnits: Record<string, string> = {
  seconds: "ثانیه", minutes: "دقیقه", hours: "ساعت", days: "روز", MB: "مگابایت", KB: "کیلوبایت", bytes: "بایت", bits: "بیت",
  characters: "نویسه", digits: "رقم", tries: "تلاش", passes: "دور", rows: "ردیف", keys: "کلید", codes: "کد", steps: "گام",
  devices: "دستگاه", bots: "بات", sites: "سایت", demos: "پیوند", messages: "پیام", updates: "به‌روزرسانی", events: "رویداد",
  buttons: "دکمه", commands: "فرمان", connections: "اتصال", parts: "بخش", requests: "درخواست", addresses: "نشانی", pages: "صفحه",
  percent: "درصد", reports: "گزارش", alerts: "هشدار", columns: "ستون", pixels: "پیکسل",
};

export function unitName(unit: string, lang: Lang): string {
  return lang === "fa" ? persianUnits[unit] ?? unit : unit;
}
