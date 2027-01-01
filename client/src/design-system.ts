import { ask } from "./ask.ts";
import { backButton, buttonClass, smallButton } from "./buttons.ts";
import { pageDigits } from "./digits.ts";
import { h } from "./dom.ts";
import type { DrawnLabel } from "./messages.ts";
import { paintIcons, SvgIcons, watchLook } from "./svgIcons.ts";
import { iconSamples, savedDrawing } from "./iconPreview.ts";
import { glyph } from "./icon.ts";
import { messageMenu } from "./messageMenu.ts";
import { amountField, chipsField, field, switchInput } from "./field.ts";
import { besidePicture, pendingStatus, readyView, stepNote } from "./flow.ts";
import { choiceCard } from "./oauthCard.ts";
import { Language } from "./i18n.ts";
import { docsMenu, emptyState } from "./listPage.ts";
import { keepMenusInside } from "./menuFit.ts";
import { headerTools, siteBrand } from "./public.ts";
import { listWords } from "./panels.ts";
import { badge, methodCard, settingRow } from "./settings/row.ts";
import { unitName } from "./settings/units.ts";
import { deviceFrame } from "./shots.ts";
import { scrollStory } from "./story.ts";
import { dataTable } from "./table.ts";
import { supportLauncher } from "./support.ts";
import { Theme } from "./theme.ts";
import { toast, toastRegion } from "./toast.ts";

const palette = ["bg", "surface", "surface-2", "text", "muted", "line", "control-line", "brand", "brand-soft", "danger", "primary"];
const sizes = ["space-s", "space-m", "space-l", "space-xl", "control-s", "control", "button-icon", "button-icon-alone", "compose-row", "radius-s", "radius-m", "radius-l"];

// CLI-229 to CLI-236: how the chat shows the SVGs of a bot. Drawn for this page.
const line = '<svg viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round"><path d="M5 12l5 5L19 7"/></svg>';
const logo = '<svg viewBox="0 0 24 24"><path fill="#e9a23b" d="M3 9h18l-2 12H5z"/><path fill="none" stroke="#0b7a61" stroke-width="2" d="M8 11V7a4 4 0 0 1 8 0v4"/></svg>';
const plain = '<svg viewBox="0 0 24 24"><path d="M12 2l3 7 7 .6-5.3 4.6L18.4 22 12 17.8 5.6 22l1.7-7.8L2 9.6 9 9z"/></svg>';

function start(): void {
  const language = new Language(document.documentElement, localStorage);
  const theme = new Theme(document.documentElement, localStorage, matchMedia("(prefers-color-scheme: dark)").matches,
    document.querySelectorAll<HTMLMetaElement>('meta[name="theme-color"]'));
  const t = language.t.bind(language);
  const word = (en: string, fa: string) => language.current === "fa" ? fa : en;

  const icons = new SvgIcons(), faces = new Map<HTMLElement, DrawnLabel>();
  const paint = () => paintIcons(icons, faces, () => {});
  watchLook(paint);

  function render(): void {
    const title = word("Design system", "سیستم طراحی");
    const notify = () => toast(word("Example saved.", "نمونه ذخیره شد."));
    const open = async () => {
      if (await ask(t, word("Remove this example?", "این نمونه حذف شود؟"), "delete", true)) {
        toast(word("Example removed.", "نمونه حذف شد."));
      }
    };
    // CLI-224: the menu of one item; its last row removes something.
    const itemMenu = messageMenu(document.body);
    const menuButton: HTMLElement = h("button", { type: "button", onclick: () => {
      const box = menuButton.getBoundingClientRect();
      itemMenu.open([{ label: t("reply"), run: notify }, { label: t("copy"), run: notify },
        { label: t("delete"), glyph: "trash", danger: true, run: open }], box.left, box.bottom, () => menuButton.focus());
    } }, word("Item menu", "منوی یک مورد"));
    const section = (name: string, ...content: HTMLElement[]) =>
      h("section", { class: "gallery-section" }, h("h2", {}, name), ...content);

    faces.clear();
    const key = (text: string, svg: string, icon_only = false) => {
      const control = h("button", { type: "button", dir: "auto", onclick: notify }, text);
      faces.set(control, { text, svg, icon_only });
      return control;
    };
    const swatches = palette.map(token => {
      const sample = h("span", { class: "gallery-swatch", "aria-hidden": "true" });
      sample.style.backgroundColor = `var(--${token})`;
      return h("li", {}, sample, h("code", { dir: "ltr" }, `--${token}`));
    });
    const dimensions = sizes.map(token => {
      const sample = h("span", { class: "gallery-size", "aria-hidden": "true" });
      sample.style.inlineSize = `var(--${token})`;
      return h("li", {}, sample, h("code", { dir: "ltr" }, `--${token}`));
    });
    const normal = h("input", { id: "gallery-name", value: word("Example workspace", "فضای کار نمونه") });
    const invalid = h("input", { id: "gallery-email", type: "email", value: "invalid", "aria-invalid": "true",
      "aria-describedby": "gallery-email-error", dir: "ltr" });
    const disabled = h("input", { id: "gallery-disabled", value: word("Read only", "فقط خواندنی"), disabled: true });
    // CLI-207: the controls of the admin settings.
    const chips = chipsField({ words: ["DELETE", "حذف"], split: listWords, label: t("settingAddWord"), add: t("settingAdd"),
      remove: value => t("settingRemoveWord").replace("{word}", value), onchange: () => {} });
    const amount = (value: string, wrong: boolean) => amountField(h("input", { type: "text", inputmode: "numeric", "aria-label": word("Kept for", "مدت نگهداری"),
      value: pageDigits(value, language.current), "aria-invalid": String(wrong) }), unitName("days", language.current));
    const docs = docsMenu("apps", t, () => toast(word("Guide selected.", "راهنما انتخاب شد."), "info"));
    const heading = word("Sample workspace", "فضای کار نمونه");

    document.title = title;
    document.body.replaceChildren(h("main", { class: "wide design-system" },
      h("header", { class: "site" }, siteBrand(t("appName"), path => location.assign(path)),
        headerTools(language, theme, () => { language.toggle(); render(); }, h("span"))),
      h("div", { class: "gallery-body" },
        h("h1", {}, title),
        section(word("Color and typography", "رنگ و تایپوگرافی"),
          h("ul", { class: "gallery-tokens" }, ...swatches),
          h("div", { class: "gallery-type" },
            h("p", { class: "landing-title" }, heading),
            h("p", { class: "gallery-title" }, heading),
            h("p", {}, word("Body text and mixed direction", "متن اصلی و جهت‌های ترکیبی"), " ", h("bdi", {}, "mysite.example"),
              h("span", { class: "note" }, " · ", word("Supporting text", "متن راهنما"))),
            h("code", { dir: "ltr" }, "dalan http 3000"))),
        section(word("Spacing and sizing", "فاصله‌ها و اندازه‌ها"), h("ul", { class: "gallery-tokens" }, ...dimensions)),
        section(word("Buttons and menus", "دکمه‌ها و منوها"),
          h("div", { class: "row wrap" },
            h("button", { type: "button", class: buttonClass("primary"), onclick: notify }, t("save")),
            h("button", { type: "button", class: buttonClass("plain"), onclick: open }, word("Open dialogue", "باز کردن پنجره")),
            h("button", { type: "button", disabled: true }, word("Disabled", "غیرفعال")),
            smallButton(t("delete"), open, "danger"), backButton(t("back"), notify), docs, menuButton,
            // CLI-225: a request on its way.
            h("button", { type: "button", class: "danger busy", disabled: true, "aria-busy": "true" }, glyph("trash"), word("In progress", "در حال انجام"))),
          itemMenu.element),
        section(t("buttonIcons"), ...[true, false].map(tint => h("div", { class: "row icon-row" },
          iconSamples(savedDrawing("/icons/icon-192.png"), tint), t(tint ? "buttonIconTint" : "buttonIconOwn"))),
          h("div", { class: "row inline with-icons" }, key(word("Text colour", "رنگ متن"), line), key(word("Own colours", "رنگ خودش"), logo),
            key(word("No colour", "بی‌رنگ"), plain)),
          h("div", { class: "row inline with-icons" }, key(t("save"), line, true), key(word("Broken icon", "آیکن خراب"), "<svg><path", true))),
        section(word("Fields and states", "فیلدها و حالت‌ها"),
          settingRow(word("Workspace", "فضای کار"), word("The name shown in lists", "نامی که در فهرست‌ها دیده می‌شود"),
            field(normal.id, t("name"), normal)),
          settingRow(word("Contact", "تماس"), word("Example of field validation", "نمونه‌ی اعتبارسنجی فیلد"),
            field(invalid.id, t("email"), invalid), h("p", { id: "gallery-email-error", class: "error" },
              word("Enter a valid email address.", "نشانی ایمیل معتبری وارد کنید.")),
            field(disabled.id, word("Unavailable", "در دسترس نیست"), disabled)),
          settingRow(word("Switch", "سوییچ"), word("Saves at once", "همان لحظه ذخیره می‌شود"),
            switchInput(word("On", "روشن"), true), switchInput(word("Off", "خاموش"), false), switchInput(word("Read only", "فقط خواندنی"), false, true)),
          settingRow(word("Amount", "مقدار"), word("A number with its unit, then a wrong one", "عدد با واحدش، و یک عدد نادرست"), amount("180", false), amount("5", true)),
          settingRow(word("List of words", "فهرست کلمه‌ها"), word("Each word can be removed", "هر کلمه را می‌توان حذف کرد"), chips.element),
          // CLI-190: choice cards: one chosen, one plain, one this server cannot do (its reason under it).
          settingRow(t("authReqTitle"), t("authReqHelp"), h("div", { class: "radio-cards choices", role: "radiogroup", "aria-label": t("authReqTitle") },
            choiceCard("gallery-method", "ANY", true, t("methAny"), t("methAnyNote"), null, notify),
            choiceCard("gallery-method", "EMAIL", false, t("methEmail"), t("methEmailNote"), null, notify),
            choiceCard("gallery-method", "PHONE", false, t("methPhone"), t("methPhoneNote"), t("methNoSms"), notify)))),
        section(word("Cards, tables and status", "کارت‌ها، جدول‌ها و وضعیت"),
          methodCard(t("email"), "mail", true, t, smallButton(t("change"), notify), "test@example.com"),
          dataTable(word("Sample table", "جدول نمونه"), [t("name"), word("Status", "وضعیت")],
            h("tbody", {}, h("tr", {}, h("td", {}, heading), h("td", {}, badge(true, t))),
              h("tr", {}, h("td", { dir: "ltr" }, "mysite.example"), h("td", {}, badge(false, t))))),
          pendingStatus(word("Waiting for the workspace…", "در انتظار فضای کار…")),
          h("div", { class: "waiting ready" },
            readyView([word("The workspace is ready.", "فضای کار آماده است.")], smallButton(t("open"), notify, "primary"))),
          emptyState("apps", t("myApps"), word("New apps appear here.", "برنامه‌های جدید را اینجا می‌بینید."))),
        // CLI-198, CLI-204: the frames of the product pictures and the scroll story, for the pages about Dalan Console.
        section(word("Product pictures", "عکس‌های محصول"),
          h("div", { class: "gallery-devices" }, deviceFrame("desktop-threads", language.current), deviceFrame("chat", language.current))),
        section(word("Scroll story", "روایت با پیمایش"),
          scrollStory([
            { shot: "models", tone: "violet", label: word("First label", "برچسب اول"), title: word("The step in the middle is shown", "قدم وسط صفحه دیده می‌شود"),
              text: word("The picture changes with the text.", "عکس همراه متن عوض می‌شود."), points: [word("One point", "یک نکته"), word("Another point", "یک نکته‌ی دیگر")] },
            { shot: "projects", tone: "blue", label: word("Second label", "برچسب دوم"), title: word("The next step", "قدم بعدی"),
              text: word("On a phone each step has its own picture.", "روی گوشی هر قدم عکس خودش را دارد."), points: [word("One point", "یک نکته")] },
          ], language.current)),
        // CLI-162: what a guide step needs and gives, and its picture beside it.
        section(word("Guide step", "مرحله‌ی راهنما"), besidePicture(deviceFrame("new-project", language.current),
          stepNote("needs", word("You need", "پیش‌نیاز"), [word("A folder on the computer", "یک پوشه روی کامپیوتر")]),
          h("p", {}, word("Do one thing here.", "در اینجا یک کار انجام دهید.")),
          stepNote("result", word("You should see", "نتیجه"), [word("The new project", "پروژه‌ی جدید")]))),
        section(word("Notifications", "اعلان‌ها"),
          h("div", { class: "row wrap" },
            smallButton(word("Success", "موفقیت"), notify),
            smallButton(word("Information", "اطلاع‌رسانی"), () => toast(word("Example notice.", "اعلان نمونه."), "info")),
            smallButton(word("Error", "خطا"), () => toast(word("Example failed.", "نمونه ناموفق بود."), "error"))))),
      ), toastRegion(), supportLauncher(t, notify));
    paint();
  }

  keepMenusInside();
  render();
}

if (/^\/design-system\/?$/i.test(location.pathname) && document.querySelector('meta[name="dalan-design-system"][content="development"]')) {
  start();
}
