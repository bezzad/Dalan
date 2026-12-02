// CLI-77: the Building group has only the Access keys section (the keys and the ready prompt), for an approved builder or
// an admin (CLI-30). There is no Builder section: My bots and My apps say what a user who cannot build yet must do (CLI-23).
// CLI-159: the switch "Receive beta versions of the agent" (ADM-32) is here too, as only builders run an agent.
import { agentsPart } from "../agents.ts";
import { api } from "../api.ts";
import { errorText, type App } from "../app.ts";
import { h } from "../dom.ts";
import { toast } from "../toast.ts";
import { settingRow } from "./row.ts";

export function keysSection(app: App): HTMLElement {
  const t = app.language.t.bind(app.language);
  const box = h("input", { id: "agent-beta", type: "checkbox", disabled: true });
  api.agentChannel().then(channel => { box.checked = channel.beta; box.disabled = false; }).catch(() => undefined);
  box.addEventListener("change", () => {
    box.disabled = true;
    api.setAgentChannel(box.checked)
      .then(() => toast(t("saved")))
      .catch(error => { box.checked = !box.checked; toast(t(errorText(error)), "error"); })
      .finally(() => { box.disabled = false; });
  });
  return h("div", { class: "rows" }, agentsPart(app),
    settingRow(t("agentBetaLabel"), t("agentBetaHelp"), h("label", { class: "check", for: "agent-beta" }, box, h("span", {}, t("on")))));
}
