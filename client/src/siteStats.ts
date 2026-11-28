// CLI-114: site statistics under the cards of the admin overview (ADM-25): a range, a card per number, a bar chart of the
// chosen card by day, and the top pages. The numbers come from the server; nothing here counts.
import { api, type AdminUser, type Funnel, type FunnelStep, type SiteStats, type StatsDay } from "./api.ts";
import { adminDetailPath } from "./settings/model.ts";
import { barChart } from "./chart.ts";
import { h } from "./dom.ts";
import type { Language, TextKey } from "./i18n.ts";

export type StatKey = Exclude<keyof StatsDay, "day">;

/** The cards in order; the first is charted when the page opens. */
export const statKeys: readonly StatKey[] = ["visitors", "views", "users", "bots", "sites", "demos"];

const statTitles: Record<StatKey, TextKey> = {
  visitors: "statVisitors", views: "statViews", users: "statNewUsers", bots: "statNewBots", sites: "statNewSites", demos: "statNewDemos",
};

/** The ranges the admin may pick, in days, and the one shown first. */
export const ranges: readonly number[] = [7, 30, 90];
export const startRange = 30;

/** A card: the range total, today and all time. */
export function statCard(stats: SiteStats, key: StatKey): { total: number; today: number; all: number } {
  return {
    total: stats.days.reduce((sum, day) => sum + day[key], 0),
    today: stats.days.at(-1)?.[key] ?? 0,
    all: stats.totals[key],
  };
}

/** The share of each top page against the most visited one, 0 to 100, for its bar. */
export function pageShares(pages: SiteStats["top_pages"]): number[] {
  const max = Math.max(1, ...pages.map(page => page.views));
  return pages.map(page => Math.round((page.views / max) * 100));
}

const stepTitles: Record<FunnelStep, TextKey> = {
  joined: "stepJoined", asked: "stepAsked", builder: "stepBuilder", made: "stepMade", connected: "stepConnected", used: "stepUsed",
};

/** CLI-115: a funnel row: its share of the joined users and the drop from the step before (null for the first), both in whole percent. */
export function funnelRows(steps: Funnel["steps"]): { step: FunnelStep; users: number; share: number; drop: number | null }[] {
  const joined = Math.max(1, steps[0]?.users ?? 0);
  return steps.map((row, index) => {
    const before = index === 0 ? null : steps[index - 1]!.users;
    return {
      ...row,
      share: Math.round((row.users / joined) * 100),
      drop: before === null ? null : before === 0 ? 0 : Math.round(((before - row.users) / before) * 100),
    };
  });
}

/** The section; it loads itself and draws again when the range or the card changes. */
export function siteStatsSection(language: Language, failed: (error: unknown) => void, go: (path: string) => void): HTMLElement {
  const t = language.t.bind(language);
  const n = (value: number) => language.number(value);
  const section = h("section", { class: "site-stats column" });
  let days = startRange;
  let chosen: StatKey = statKeys[0]!;
  let stats: SiteStats | null = null;
  let funnel: Funnel | null = null;
  const stuckPlace = h("div", { class: "column" });

  const rangeButtons = ranges.map(count => {
    const button = h("button", { type: "button", class: "small", "aria-pressed": String(count === days) }, t("statDays").replace("{n}", n(count)));
    button.addEventListener("click", () => {
      days = count;
      rangeButtons.forEach((other, index) => other.setAttribute("aria-pressed", String(ranges[index] === count)));
      load();
    });
    return button;
  });
  const head = h("div", { class: "line" }, h("h2", {}, t("siteStats")), h("div", { class: "segments", role: "group", "aria-label": t("statRange") }, ...rangeButtons));
  const body = h("div", { class: "column" });
  section.append(head, body);

  function draw(): void {
    if (!stats) return;
    const current = stats;
    const cards = h("div", { class: "stats" }, ...statKeys.map(key => {
      const card = statCard(current, key);
      return h("button", {
        type: "button", class: key === chosen ? "card stat chosen" : "card stat", "aria-pressed": String(key === chosen),
        onclick: () => { chosen = key; draw(); },
      }, h("strong", { class: "number" }, n(card.total)), h("span", {}, t(statTitles[key])),
      h("span", { class: "note" }, t("statTodayAll").replace("{d}", n(card.today)).replace("{a}", n(card.all))));
    }));
    const chartDays = current.days.map(day => ({ label: `${language.day(`${day.day!}T12:00:00Z`)}: ${n(day[chosen])}`, value: day[chosen] }));
    const top = Math.max(0, ...chartDays.map(day => day.value));
    const summary = `${t(statTitles[chosen])}. ${chartDays.map(day => day.label).join("; ")}`;
    const chart = h("div", { class: "card column" }, h("h3", {}, t(statTitles[chosen])), barChart(chartDays, summary, n(top)));
    const shares = pageShares(current.top_pages);
    const pages = h("div", { class: "card column" }, h("h3", {}, t("topPages")),
      current.top_pages.length === 0
        ? h("p", { class: "note" }, t("noViews"))
        : h("ol", { class: "top-pages" }, ...current.top_pages.map((page, index) => {
          const share = h("span", { class: "share" });
          // Set through the style object: the page's CSP blocks style attributes.
          share.style.inlineSize = `${shares[index]}%`;
          return h("li", {}, share, h("code", { dir: "ltr" }, page.path), h("span", { class: "count" }, n(page.views)));
        })));
    body.replaceChildren(cards, chart, pages, ...(funnel ? [funnelCard(funnel)] : []),
      h("p", { class: "note" }, t("statsPrivacy").replace("{z}", current.time_zone)));
  }

  // ---- CLI-115: where new users of the range stop (ADM-26), and who stopped at a step (ADM-27) ----
  function funnelCard(shown: Funnel): HTMLElement {
    const rows = funnelRows(shown.steps);
    return h("div", { class: "card column" }, h("h3", {}, t("funnelTitle")), h("p", { class: "note" }, t("funnelHelp")),
      h("ul", { class: "funnel" }, ...rows.map((row, index) => {
        const bar = h("span", { class: "share" });
        bar.style.inlineSize = `${row.share}%`;
        const parts = [bar, h("span", { class: "name" }, t(stepTitles[row.step])),
          h("span", { class: "count" }, n(row.users)),
          h("span", { class: "drop note", dir: "ltr" }, row.drop === null ? "" : `−${n(row.drop)}${language.current === "fa" ? "٪" : "%"}`)];
        // The last step has no next one, so nobody is stuck at it.
        return h("li", {}, index === rows.length - 1 ? h("div", { class: "row-line" }, ...parts)
          : h("button", { type: "button", class: "row-line", onclick: () => showStuck(row.step) }, ...parts));
      })), stuckPlace);
  }

  function showStuck(step: FunnelStep): void {
    api.adminFunnel(days, step).then(answer => {
      const users = answer.stuck ?? [];
      stuckPlace.replaceChildren(h("h3", {}, t("funnelStuck").replace("{s}", t(stepTitles[step]))),
        users.length === 0 ? h("p", { class: "note" }, t("noResults")) : h("ul", { class: "rows" }, ...users.map(userLine)));
    }, failed);
  }

  function userLine(user: AdminUser): HTMLElement {
    const path = adminDetailPath("users", user.id);
    return h("li", {}, h("div", { class: "line" },
      h("a", { href: path, dir: "auto", onclick: (event: Event) => { event.preventDefault(); go(path); } }, user.name),
      h("span", { class: "note", dir: "ltr" }, user.phone ?? user.email ?? ""),
      h("span", { class: "note" }, language.day(user.created_at))));
  }

  function load(): void {
    stuckPlace.replaceChildren();
    Promise.all([api.adminStats(days), api.adminFunnel(days)]).then(([nextStats, nextFunnel]) => {
      stats = nextStats;
      funnel = nextFunnel;
      draw();
    }, failed);
  }
  load();
  return section;
}
