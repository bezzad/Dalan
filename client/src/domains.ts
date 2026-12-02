// CLI-157, CLI-158: an app on the builder's own domain (SITE-45 to SITE-51). The records to add, the states, the live
// checks and the guide's steps live here once: the "My domain" card of an app's page and the guide /guide/domain both use
// them. ADM-33: the admin's card of every own domain.
import { api, type Domain, type DomainCheck, type DomainRecord, type Site, type SiteDomains } from "./api.ts";
import { errorText } from "./app.ts";
import { ask } from "./ask.ts";
import { h } from "./dom.ts";
import { chooser, command, flow, type FlowStep } from "./flow.ts";
import type { TextKey } from "./i18n.ts";
import { glyph } from "./icon.ts";
import { siteChoice } from "./setupGuides.ts";
import { toast } from "./toast.ts";

type T = (key: TextKey) => string;

/** CLI-158: the address of the domain guide, for one app and, when known, one domain. */
export function domainGuidePath(site?: string | null, host?: string | null): string {
  const query = new URLSearchParams();
  if (site) query.set("site", site);
  if (host) query.set("domain", host);
  const text = query.toString();
  return `/guide/domain${text ? `?${text}` : ""}`;
}

/** CLI-158: what the guide's address asks for. */
export function domainGuideQuery(search: string): { site: string | null; host: string | null } {
  const query = new URLSearchParams(search);
  return {
    site: query.get("site")?.trim().toLowerCase() || null,
    host: query.get("domain")?.trim().toLowerCase().replace(/\.$/, "") || null,
  };
}

/** CLI-157: the words of a state. */
export function stateText(state: Domain["state"]): TextKey {
  return state === "active" ? "domainStateActive" : state === "failed" ? "domainStateFailed" : "domainStateWaiting";
}

/** CLI-157, CLI-158: a check's reason in plain words (SITE-47). */
export function problemText(code: string | null | undefined): TextKey | null {
  switch (code) {
    case "txt_missing": return "problemTxtMissing";
    case "txt_wrong": return "problemTxtWrong";
    case "points_missing": return "problemPointsMissing";
    case "points_other_site": return "problemPointsOtherSite";
    case "points_elsewhere": return "problemPointsElsewhere";
    case "dns_error": return "problemDnsError";
    default: return null;
  }
}

/** CLI-158: the wait before the next check: 1.5 times the last one, at most `max` (it starts at 5 seconds). */
export function slower(ms: number, max = maxWaitMs): number {
  return Math.min(Math.round(ms * 1.5), max);
}

/** CLI-158: the first and the longest wait between two checks of the guide. */
export const firstWaitMs = 5_000;
export const maxWaitMs = 60_000;

/** One part of the live box. */
export interface CheckPart { key: "txt" | "points" | "certificate"; text: TextKey; done: boolean; problem: TextKey | null }

/** CLI-158: the three parts of a check, each with its own state and, when it waits, why. */
export function checkParts(check: Pick<DomainCheck, "txt" | "points" | "certificate" | "txt_error" | "points_error">): CheckPart[] {
  const ready = check.txt && check.points;
  return [
    { key: "txt", text: "partTxt", done: check.txt, problem: check.txt ? null : problemText(check.txt_error) },
    { key: "points", text: "partPoints", done: check.points, problem: check.points ? null : problemText(check.points_error) },
    { key: "certificate", text: "partCertificate", done: ready && check.certificate, problem: ready && !check.certificate ? "problemCertificate" : null },
  ];
}

/** SITE-47: the pointer record (CNAME, or A for a main domain) and the TXT record. */
export function pointerRecord(domain: Domain): DomainRecord | undefined {
  return domain.records.find(record => record.type !== "TXT");
}

export function txtRecord(domain: Domain): DomainRecord | undefined {
  return domain.records.find(record => record.type === "TXT");
}

/** One record: its type and name (with Copy), then its value as a command line with Copy (docs/UI.md). */
export function recordView(record: DomainRecord, t: T): HTMLElement {
  return h("div", { class: "dns-record" },
    h("div", { class: "dns-head" },
      h("span", { class: "badge off", dir: "ltr" }, record.type),
      h("span", { class: "note" }, t("domainRecordName")),
      h("code", { dir: "ltr" }, record.name),
      h("button", {
        type: "button", class: "link small", "aria-label": `${t("copy")} ${record.name}`, onclick: async () => {
          await navigator.clipboard.writeText(record.name);
          toast(t("copied"));
        },
      }, t("copy"))),
    h("span", { class: "note" }, t("domainRecordValue")),
    command(record.value, t));
}

/**
 * CLI-158: a waiting box that checks by itself: first after `firstWaitMs`, then slower up to `maxWaitMs`, only while the
 * tab is visible; "Check now" asks at once. Each part shows its own state. When `check` says all is done, `ready` takes
 * the box's place for good.
 */
export function liveChecks(t: T, check: () => Promise<DomainCheck | null>, ready: (result: DomainCheck) => HTMLElement): HTMLElement {
  const list = h("ul", { class: "check-parts" });
  const now = h("button", { type: "button", class: "small" }, t("domainCheckNow"));
  const box = h("div", { class: "waiting checks", role: "status" },
    h("div", { class: "check-head" }, h("span", { class: "spinner", "aria-hidden": "true" }), h("span", { class: "check-title" }, t("domainWaiting")), now),
    list);
  let wait = firstWaitMs;
  let timer = 0;
  let busy = false;
  let done = false;
  let started = false;

  const draw = (parts: CheckPart[]) => list.replaceChildren(...parts.map(part => h("li", { class: part.done ? "done" : "" },
    h("span", { class: part.done ? "ready-mark" : "part-wait", "aria-hidden": "true" }, ...(part.done ? [glyph("tick")] : [])),
    h("span", { class: "part-text" }, h("span", {}, t(part.text)), ...(part.problem ? [h("span", { class: "note" }, t(part.problem))] : [])))));
  draw(checkParts({ txt: false, points: false, certificate: false, txt_error: null, points_error: null }));

  const schedule = () => {
    window.clearTimeout(timer);
    if (done || (started && !box.isConnected)) return;
    if (document.hidden) return; // visibilitychange starts it again
    timer = window.setTimeout(() => void ask(), wait);
    wait = slower(wait);
  };
  const ask = async () => {
    if (done || busy || (started && !box.isConnected)) return;
    started = true;
    busy = true;
    now.disabled = true;
    const result = await check().catch(() => null);
    busy = false;
    now.disabled = false;
    if (result) {
      const parts = checkParts(result);
      draw(parts);
      if (parts.every(part => part.done)) {
        done = true;
        document.removeEventListener("visibilitychange", visible);
        box.classList.add("ready");
        box.replaceChildren(h("span", { class: "ready-mark big", "aria-hidden": "true" }, glyph("tick")), ready(result));
        return;
      }
    }
    schedule();
  };
  const visible = () => {
    if (!box.isConnected && started) {
      document.removeEventListener("visibilitychange", visible);
      return;
    }
    if (!document.hidden && !busy) {
      wait = firstWaitMs;
      void ask();
    }
  };
  now.addEventListener("click", () => {
    wait = firstWaitMs;
    window.clearTimeout(timer);
    void ask();
  });
  document.addEventListener("visibilitychange", visible);
  queueMicrotask(() => void ask());
  return box;
}

/** CLI-158: what takes the live box's place when all is done: "Your domain is active" and its link. */
export function activeView(t: T, url: string): HTMLElement {
  return h("div", { class: "ready-text column" },
    h("strong", {}, t("domainActiveTitle")),
    h("a", { href: url, target: "_blank", rel: "noopener", dir: "ltr" }, url),
    h("span", { class: "note" }, t("domainFirstVisit")));
}

/** CLI-158: the guide's steps for one domain of one app, with its real records. */
export function domainSteps(t: T, siteId: number, domain: Domain): FlowStep[] {
  const pointer = pointerRecord(domain);
  const txt = txtRecord(domain);
  return [
    { title: t("domainStepPanel"), body: [h("p", {}, t("domainStepPanelText"))] },
    {
      title: t("domainStepPointer"),
      body: [h("p", {}, t(pointer?.type === "A" ? "domainStepPointerA" : "domainStepPointerCname")), ...(pointer ? [recordView(pointer, t)] : [])],
    },
    { title: t("domainStepTxt"), body: [h("p", {}, t("domainStepTxtText")), ...(txt ? [recordView(txt, t)] : [])] },
    { title: t("domainStepCdn"), body: [h("p", {}, t("domainStepCdnText"))] },
    {
      title: t("domainStepWait"),
      body: [h("p", {}, t("domainStepWaitText")),
        liveChecks(t, async () => {
          try {
            return await api.checkDomain(siteId, domain.id);
          } catch {
            return null; // too many checks or offline: the next round tries again
          }
        }, result => activeView(t, result.domain.url))],
    },
  ];
}

/** CLI-158: common problems in plain words, under the steps. */
export function problemsView(t: T): HTMLElement {
  const items: TextKey[] = ["problemTxtMissing", "problemPointsOtherSite", "problemPointsElsewhere", "domainPasskeyNote"];
  return h("section", { class: "card column problems" }, h("h3", {}, t("domainProblems")),
    h("ul", { class: "ticks" }, ...items.map(key => h("li", {}, glyph("chevron"), h("span", {}, t(key))))));
}

export interface DomainFlowContext {
  t: T;
  n: (value: number) => string;
  go: (path: string) => void;
}

/**
 * CLI-158: the guide for a logged-in builder. With no app chosen, the builder's apps; with an app and no domain, its
 * domains and the field to add one; with both, the steps for that domain.
 */
export function domainFlow(context: DomainFlowContext, search: string): HTMLElement {
  const { t, n } = context;
  const element = h("div", { class: "flow-page" });
  const failed = (failure: unknown) => toast(t(errorText(failure)), "error");
  const asked = domainGuideQuery(search);

  const pick = (site: string | null, host: string | null) => {
    history.replaceState(history.state, "", domainGuidePath(site, host));
    void draw(site, host);
  };

  async function draw(siteName: string | null, host: string | null): Promise<void> {
    try {
      const mine = await api.mySites();
      if (mine.sites.length === 0) {
        element.replaceChildren(h("section", { class: "card" }, h("p", {}, t("domainNoApps")),
          h("div", { class: "row" }, h("button", { type: "button", class: "primary", onclick: () => context.go("/guide/site") }, t("docsSite")))));
        return;
      }
      const site = mine.sites.find(each => each.name === siteName) ?? null;
      if (!site) {
        element.replaceChildren(flow([{ title: t("domainPickSite"), body: [appChooser(mine.sites, name => pick(name, null))] }], n));
        return;
      }
      const domains = await api.siteDomains(site.id);
      const domain = domains.domains.find(each => each.host === host) ?? null;
      const head = h("p", { class: "note chosen" }, h("bdi", { dir: "ltr" }, site.name), " · ",
        h("button", { type: "button", class: "link", onclick: () => pick(null, null) }, t("domainChange")));
      if (!domain) {
        element.replaceChildren(flow([{ title: t("domainAddTitle"), body: [head, domainPicker(site, domains, chosen => pick(site.name, chosen))] }], n));
        return;
      }
      const top = h("p", { class: "note chosen" }, h("bdi", { dir: "ltr" }, `${site.name} → ${domain.host}`), " · ",
        h("button", { type: "button", class: "link", onclick: () => pick(site.name, null) }, t("domainChange")));
      element.replaceChildren(top, flow(domainSteps(t, site.id, domain), n), problemsView(t));
    } catch (failure) {
      failed(failure);
      element.replaceChildren(h("p", { class: "error" }, t(errorText(failure))));
    }
  }

  /** CLI-147: the builder's apps as one list; "New app" opens the site guide. */
  function appChooser(sites: Site[], chosen: (name: string) => void): HTMLElement {
    return chooser(t("domainPickSite"), sites.map(site => siteChoice(t, site)), t("newApp"), null,
      id => id === "new" ? context.go("/guide/site") : chosen(id));
  }

  /** The app's domains as one list, "New domain" last; with none, or with New, the field to add one. */
  function domainPicker(site: Site, domains: SiteDomains, chosen: (host: string) => void): HTMLElement {
    const place = h("div", { class: "column" });
    const form = addForm(t, domains, async host => {
      const made = await api.addDomain(site.id, host);
      toast(t("domainAdded"));
      chosen(made.host);
    });
    const items = domains.domains.map(domain => ({
      id: domain.host, name: domain.host, note: t(stateText(domain.state)),
      face: h("span", { class: "avatar site-face", "aria-hidden": "true" }, glyph("globe")),
    }));
    const drawPicker = (open: boolean) => place.replaceChildren(
      ...(items.length > 0 ? [chooser(t("myDomain"), items, t("newDomain"), open ? "new" : null, id => id === "new" ? drawPicker(true) : chosen(id))] : []),
      ...(open || items.length === 0 ? [form] : []));
    drawPicker(false);
    return place;
  }

  void draw(asked.site, asked.host);
  return element;
}

/** CLI-157: the field and Add; `add` gets the typed host. Off: one line that says so. */
function addForm(t: T, domains: SiteDomains, add: (host: string) => Promise<void>): HTMLElement {
  if (!domains.enabled) return h("p", { class: "note" }, t("domainsOff"));
  const input = h("input", {
    id: "domain-host", type: "text", dir: "ltr", inputmode: "url", autocapitalize: "none", autocomplete: "off", spellcheck: "false",
    placeholder: "www.example.ir",
  });
  const button = h("button", { type: "submit", class: "primary" }, t("addDomain"));
  return h("form", {
    class: "column domain-add", onsubmit: async (event: Event) => {
      event.preventDefault();
      const host = input.value.trim();
      if (!host) {
        input.focus();
        return;
      }
      button.disabled = true;
      try {
        await add(host);
        input.value = "";
      } catch (failure) {
        toast(t(errorText(failure)), "error");
      } finally {
        button.disabled = false;
      }
    },
  },
  h("label", { for: "domain-host" }, t("domainField")),
  h("div", { class: "row domain-field" }, input, button),
  h("p", { class: "note" }, t(domains.main_domains ? "domainFieldNote" : "domainMainNote")));
}

/**
 * CLI-157: "My domain" on an app's page: each domain with its state, the records while it waits, Check, the guide and
 * Remove; then the field to add one. A passkey site says that the passkey works only on the Dalan address (SITE-51).
 */
export function domainCard(t: T, site: Site, go: (path: string) => void): HTMLElement {
  const inner = h("div", { class: "column" }, h("p", { class: "note" }, t("loading")));
  const element = h("section", { class: "card column domains" },
    h("h2", {}, t("myDomain")), h("p", { class: "note" }, t("myDomainNote")), inner);

  async function load(): Promise<void> {
    try {
      draw(await api.siteDomains(site.id));
    } catch (failure) {
      inner.replaceChildren(h("p", { class: "error" }, t(errorText(failure))));
    }
  }

  function draw(domains: SiteDomains): void {
    const rows = domains.domains.map(domain => row(domain));
    inner.replaceChildren(
      rows.length > 0 ? h("ul", { class: "rows" }, ...rows) : h("p", { class: "note empty-line" }, t("myDomainEmpty")),
      ...(domains.domains.length < domains.limit ? [addForm(t, domains, async host => {
        const made = await api.addDomain(site.id, host);
        toast(t("domainAdded"));
        await load();
        go(domainGuidePath(site.name, made.host));
      })] : []),
      h("p", { class: "note" }, t("domainPasskeyNote")));
  }

  function row(domain: Domain): HTMLElement {
    const badge = h("span", { class: domain.state === "active" ? "badge ok" : domain.state === "failed" ? "badge danger" : "badge off" },
      t(stateText(domain.state)));
    const check = h("button", {
      type: "button", class: "small", onclick: async () => {
        check.disabled = true;
        try {
          const result = await api.checkDomain(site.id, domain.id);
          const problem = problemText(result.txt_error ?? result.points_error);
          if (result.domain.state === "active") toast(t("domainActiveToast"));
          else toast(t(problem ?? "domainStateWaiting"), "info");
          await load();
        } catch (failure) {
          toast(t(errorText(failure)), "error");
          check.disabled = false;
        }
      },
    }, t("domainCheck"));
    const remove = h("button", {
      type: "button", class: "small", onclick: async () => {
        if (!await ask(t, t("domainRemoveConfirm").replace("{host}", domain.host), "delete", true)) return;
        try {
          await api.removeDomain(site.id, domain.id);
          toast(t("domainRemoved"));
          await load();
        } catch (failure) {
          toast(t(errorText(failure)), "error");
        }
      },
    }, t("delete"));
    const guide = h("a", {
      class: "button small", href: domainGuidePath(site.name, domain.host),
      onclick: (event: Event) => { event.preventDefault(); go(domainGuidePath(site.name, domain.host)); },
    }, glyph("book"), h("span", {}, t("domainGuideLink")));
    const problem = problemText(domain.error);
    const waiting = domain.state !== "active";
    return h("li", { class: `domain ${domain.state}` },
      h("div", { class: "line" },
        h("div", { class: "who" },
          h("strong", { dir: "ltr" }, domain.host),
          domain.state === "active"
            ? h("a", { class: "note", dir: "ltr", href: domain.url, target: "_blank", rel: "noopener" }, domain.url)
            : h("span", { class: "note" }, t(problem ?? "domainRecordsHint"))),
        badge,
        ...(waiting ? [check, guide] : []), remove),
      ...(waiting ? [h("div", { class: "column dns-records" }, ...domain.records.map(record => recordView(record, t)))] : []));
  }

  void load();
  return element;
}

/** ADM-33: every own domain for the admin: host, app, owner, state, last check, and Remove (asks first). */
export function adminDomainsSection(t: T, when: (iso: string | null) => string, go: (path: string) => void,
  userPath: (id: number) => string): HTMLElement {
  const inner = h("div", { class: "column" });
  const element = h("section", { class: "card column admin-domains" }, h("h2", {}, t("adminDomains")), inner);

  async function load(): Promise<void> {
    try {
      const domains = await api.adminDomains();
      if (domains.length === 0) {
        inner.replaceChildren(h("p", { class: "note" }, t("adminDomainsEmpty")));
        return;
      }
      inner.replaceChildren(h("div", { class: "table-wrap" }, h("table", { class: "admin-table" },
        h("thead", {}, h("tr", {}, ...(["domainField", "adminDomainSite", "adminDomainOwner", "adminDomainState", "adminDomainChecked"] as const)
          .map(key => h("th", {}, t(key))), h("th", {}))),
        h("tbody", {}, ...domains.map(domain => h("tr", {},
          h("td", { dir: "ltr" }, domain.host),
          h("td", { dir: "ltr" }, domain.site),
          h("td", {}, h("a", {
            href: userPath(domain.owner_user_id),
            onclick: (event: Event) => { event.preventDefault(); go(userPath(domain.owner_user_id)); },
          }, String(domain.owner_user_id))),
          h("td", {}, t(stateText(domain.state))),
          h("td", {}, when(domain.last_checked_at)),
          h("td", {}, h("button", {
            type: "button", class: "small danger", onclick: async () => {
              if (!await ask(t, t("domainRemoveConfirm").replace("{host}", domain.host), "delete", true)) return;
              try {
                await api.adminRemoveDomain(domain.id);
                toast(t("domainRemoved"));
                await load();
              } catch (failure) {
                toast(t(errorText(failure)), "error");
              }
            },
          }, t("delete")))))))));
    } catch (failure) {
      inner.replaceChildren(h("p", { class: "error" }, t(errorText(failure))));
    }
  }

  void load();
  return element;
}
