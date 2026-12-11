// The login screen: the Dalan gate, then one card: the password form first (CLI-62), under it one button per other way
// (CLI-36). GitHub (AUTH-27), email code (AUTH-24, AUTH-25), SMS code (AUTH-11, AUTH-12), password (AUTH-14) and the
// development login (AUTH-06). Send again with a countdown (CLI-61). The look (CLI-112): ngrok's login card, its principles only.
import { backButton } from "./buttons.ts";
import { ApiError, api, type AuthSettings, type LoginAnswer, type User } from "./api.ts";
import { errorText } from "./app.ts";
import { latinDigits, phoneNumber } from "./digits.ts";
import { h } from "./dom.ts";
import { field as controlField } from "./field.ts";
import { type Language, type LangStorage, type TextKey, texts } from "./i18n.ts";
import { glyph } from "./icon.ts";
import { gate } from "./logo.ts";
import { peekNext, rememberNext } from "./next.ts";
import { solve } from "./pow.ts";
import { type Theme, themeButton } from "./theme.ts";
import { isTotpStep, totpTicketIn } from "./totp.ts";
import { readSmsCode } from "./webOtp.ts";

type Channel = "sms" | "email";
type Way = Channel | "github" | "google";
type Mode = Channel | "dev";

/** CLI-36: set after any login on this browser; it stays after logout. */
const ReturningKey = "dalan.returning";

/** CLI-36: true when this browser logged in before. Storage that fails (private mode) is a new browser. */
export function isReturning(storage?: LangStorage): boolean {
  try {
    return (storage ?? localStorage).getItem(ReturningKey) === "1";
  } catch {
    return false;
  }
}

export function markReturning(storage?: LangStorage): void {
  try {
    (storage ?? localStorage).setItem(ReturningKey, "1");
  } catch {
    // Nothing to keep: the next login screen is the one for a new browser.
  }
}

/** CLI-172: only a real text key is an error on the login screen; a click event or anything else is none. */
export function loginErrorKey(value: unknown): TextKey | null {
  return typeof value === "string" && value in texts.en ? (value as TextKey) : null;
}

/** CLI-36: a new person comes for SMS; a returning one is fastest with GitHub or email. Ways that are off are left out. */
export function loginOrder(settings: AuthSettings, returning: boolean): Way[] {
  const order: Way[] = returning ? ["google", "github", "email", "sms"] : ["sms", "google", "github", "email"];
  const on = { sms: true, email: settings.email_login, github: settings.github_login, google: settings.google_login === true };
  return order.filter(way => on[way]);
}

/** CLI-62: the card opens with the password form; the other ways (CLI-36) come under it, each with a logo of its own. */
export function loginLayout(settings: AuthSettings, returning: boolean): { first: "password"; others: { way: Way; logo: "phone" | "envelope" | "github" | "google" }[] } {
  const logos = { sms: "phone", email: "envelope", github: "github", google: "google" } as const;
  return { first: "password", others: loginOrder(settings, returning).map(way => ({ way, logo: logos[way] })) };
}

/** CLI-61: seconds as m:ss, or h:mm:ss from an hour. */
export function clock(seconds: number): string {
  const s = Math.max(0, Math.ceil(seconds));
  const two = (n: number) => String(n).padStart(2, "0");
  const hours = Math.floor(s / 3600);
  const minutes = Math.floor(s / 60) % 60;
  return hours > 0 ? `${hours}:${two(minutes)}:${two(s % 60)}` : `${Math.floor(s / 60)}:${two(s % 60)}`;
}

/** An inline mark: nothing is loaded from another host. A line drawing unless `filled`. */
function mark(d: string, filled = false): SVGSVGElement {
  const ns = "http://www.w3.org/2000/svg";
  const svg = document.createElementNS(ns, "svg");
  svg.setAttribute("viewBox", "0 0 16 16");
  svg.setAttribute("aria-hidden", "true");
  const path = document.createElementNS(ns, "path");
  if (filled) {
    path.setAttribute("fill", "currentColor");
  } else {
    path.setAttribute("fill", "none");
    path.setAttribute("stroke", "currentColor");
    path.setAttribute("stroke-width", "1.5");
    path.setAttribute("stroke-linejoin", "round");
  }
  path.setAttribute("d", d);
  svg.append(path);
  return svg;
}

const githubMark = () => mark("M8 0c4.42 0 8 3.58 8 8a8.013 8.013 0 0 1-5.45 7.59c-.4.08-.55-.17-.55-.38 0-.27.01-1.13.01-2.2 0-.75-.25-1.23-.54-1.48 1.78-.2 3.65-.88 3.65-3.95 0-.88-.31-1.59-.82-2.15.08-.2.36-1.02-.08-2.12 0 0-.67-.22-2.2.82-.64-.18-1.32-.27-2-.27-.68 0-1.36.09-2 .27-1.53-1.03-2.2-.82-2.2-.82-.44 1.1-.16 1.92-.08 2.12-.51.56-.82 1.28-.82 2.15 0 3.06 1.86 3.75 3.64 3.95-.23.2-.44.55-.51 1.07-.46.21-1.61.55-2.33-.66-.15-.24-.6-.83-1.23-.82-.67.01-.27.38.01.53.34.19.73.9.82 1.13.16.45.68 1.31 2.69.94 0 .67.01 1.3.01 1.49 0 .21-.15.45-.55.38A7.995 7.995 0 0 1 0 8c0-4.42 3.58-8 8-8Z", true);
// CLI-123: a plain "G" drawn inline, in the text colour; nothing is loaded from Google.
const googleMark = () => mark("M14.5 8.2c0-.5 0-.9-.1-1.3H8v2.6h3.7a3.6 3.6 0 0 1-1.5 2.2v1.8h2.4c1.3-1.3 1.9-3.1 1.9-5.3ZM8 15c2 0 3.6-.7 4.8-1.8l-2.4-1.8c-.6.4-1.4.7-2.4.7-1.9 0-3.4-1.3-4-3H1.6v1.9A7 7 0 0 0 8 15ZM4 9.1a4.2 4.2 0 0 1 0-2.7V4.5H1.6a7 7 0 0 0 0 6.4L4 9.1ZM8 3.8c1 0 2 .4 2.8 1.1l2-2A7 7 0 0 0 1.6 4.5L4 6.4c.6-1.7 2.1-2.6 4-2.6Z", true);
const smsMark = () => mark("M2.5 2.5h11v8h-7l-3 3v-3h-1z");
const emailMark = () => mark("M1.5 3.5h13v9h-13zM1.5 3.5 8 9l6.5-5.5");

export function loginScreen(
  language: Language, theme: Theme, settings: AuthSettings, onLogin: (user: User) => void, onLanguage: () => void,
  onBack: () => void, firstError: TextKey | null = null): HTMLElement {
  const t = language.t.bind(language);
  const body = h("div", { class: "card-body" });
  // CLI-112: the card's footer row: "No account yet? Sign up with your mobile number", on the first card only.
  const foot = h("p", { class: "card-foot" });
  const links = h("p", { class: "links" });

  /** CLI-61: a 429 with Retry-After says how long to wait; never "tomorrow". */
  function failureText(failure: unknown): string {
    return failure instanceof ApiError && failure.status === 429 && failure.retryAfter > 0
      ? t("tryAgainIn").replace("{time}", clock(failure.retryAfter))
      : t(errorText(failure));
  }

  /** A form with an optional title and note, fields and one button. `action` runs on submit; a failed call shows its text. */
  function form(title: TextKey | null, note: TextKey | null, button: TextKey, fields: (Node | string)[], action: () => Promise<void>): HTMLElement {
    const error = h("p", { class: "error", role: "alert" });
    const submit = h("button", { type: "submit", class: "primary" }, t(button));
    return h("form", {
      onsubmit: async event => {
        event.preventDefault();
        submit.disabled = true;
        error.textContent = "";
        try {
          await action();
        } catch (failure) {
          error.textContent = failureText(failure);
        }
        submit.disabled = false;
      },
    },
    ...(title ? [h("h2", {}, t(title))] : []),
    ...(note ? [h("p", { class: "note" }, t(note))] : []),
    ...fields, error, submit);
  }

  /** CLI-112: a label above its box, always the same space between them; `extra` sits at the label's end. */
  function field(id: string, label: TextKey, input: Node, extra: Node | null = null): HTMLElement {
    return controlField(id, t(label), input, extra);
  }

  const backToChoices = () => backButton(t("back"), () => choices());

  /** CLI-92: a login that needs the second factor asks for the code here; any other answer is the user. */
  function loggedIn(answer: LoginAnswer): void {
    if (isTotpStep(answer)) show(totpStep(answer.ticket));
    else onLogin(answer);
  }

  /** CLI-92: the code from the authenticator app, or a recovery code (AUTH-37); "Don't ask on this device" (AUTH-44). */
  function totpStep(ticket: string): HTMLElement {
    const code = h("input", {
      id: "totp", type: "text", inputmode: "numeric", dir: "ltr", autocomplete: "one-time-code", autocapitalize: "none",
      maxlength: "32", required: true });
    const trust = h("input", { id: "totp-trust", type: "checkbox" });
    return form("totpTitle", "totpNote", "login", [
      field("totp", "totpCode", code),
      h("label", { class: "check", for: "totp-trust" }, trust, h("span", {}, t("totpTrust"))),
      backToChoices(),
    ], async () => onLogin(await api.totpLogin(ticket, latinDigits(code.value.trim()), trust.checked)));
  }

  const phoneInput = () => h("input", {
    id: "phone", type: "tel", inputmode: "tel", dir: "ltr", autocomplete: "tel", placeholder: "09121234567", required: true });
  const emailInput = () => h("input", {
    id: "email", type: "email", dir: "ltr", autocapitalize: "none", autocomplete: "email", placeholder: "sara@example.com", required: true });
  const nameInput = () => h("input", {
    id: "name", type: "text", autocomplete: "name", maxlength: String(settings.name_max_length), required: true });

  /** The two ways to get a code: SMS to a phone, or email (level 1). */
  const channels = {
    sms: {
      title: "loginTitle", note: "loginNote", sent: "codeSent", change: "changePhone", newName: "nameNeeded", label: "phone",
      input: phoneInput, clean: phoneNumber,
      ask: async (to: string) => {
        const { challenge, difficulty } = await api.challenge({ phone: to });
        return api.sendCode(to, challenge, await solve(challenge, difficulty));
      },
      verify: api.verifyCode,
    },
    email: {
      title: "emailLoginTitle", note: "emailLoginNote", sent: "emailCodeSent", change: "changeEmail", newName: "emailNameNeeded", label: "email",
      input: emailInput, clean: (text: string) => text.trim(),
      ask: async (to: string) => {
        const { challenge, difficulty } = await api.challenge({ email: to });
        return api.sendEmailCode(to, challenge, await solve(challenge, difficulty));
      },
      verify: api.verifyEmailCode,
    },
  } as const;

  /** CLI-63, CLI-186: an address asked before (`?next=`, already cleaned from the bar) wins over the current one. */
  const keepForRoundTrip = () => rememberNext(peekNext() ?? location.pathname + location.search, settings.next_seconds ?? 0);

  /** CLI-62, CLI-36: the first card: the password form, then one equal button per other way, in the order for this browser. */
  function choices(error: TextKey | null = null): void {
    const buttons = loginLayout(settings, isReturning()).others.map(({ way }) => way === "github"
      // CLI-63: GitHub sends the person back to "/", so the address is kept for after the login.
      ? h("a", {
        class: "button way github", href: "/api/auth/github",
        onclick: keepForRoundTrip,
      }, githubMark(), t("byGitHub"))
      : way === "google"
      // CLI-123: Google sends the person back to "/" too.
      ? h("a", {
        class: "button way google", href: "/api/auth/google",
        onclick: keepForRoundTrip,
      }, googleMark(), t("byGoogle"))
      : h("button", { type: "button", class: `button way ${way}`, onclick: () => open(way) },
        way === "sms" ? smsMark() : emailMark(), t(way === "sms" ? "bySms" : "byEmail")));
    const view = h("div", { class: "ways" },
      h("p", { class: "error", role: "alert" }, error ? t(error) : ""),
      password(),
      ...(buttons.length > 0 ? [h("p", { class: "or" }, h("span", {}, t("or"))), ...buttons] : []));
    show(view);
    bottomLinks(null);
    foot.hidden = false;
  }

  /** Step 1: the phone or email. The browser does the proof of work (CLI-10), then the server sends the code. */
  function askCode(channel: Channel): HTMLElement {
    const way = channels[channel];
    const target = way.input();
    const working = h("p", { class: "note", role: "status" });
    return form(way.title, way.note, "sendCode", [field(target.id, way.label, target), working, backToChoices()], async () => {
      const to = way.clean(target.value);
      working.textContent = t("preparing");
      try {
        const sent = await way.ask(to);
        show(enterCode(channel, to, sent));
      } finally {
        working.textContent = "";
      }
    });
  }

  /** Step 2: the code. A new phone or email is asked for a name too, and the same code is sent again with it. CLI-33: the email note says "check spam". */
  function enterCode(channel: Channel, to: string, sent: { retry_in: number; code_digits: number }): HTMLElement {
    const way = channels[channel];
    const code = h("input", {
      id: "code", type: "text", inputmode: "numeric", dir: "ltr", autocomplete: "one-time-code", maxlength: String(sent.code_digits), required: true });
    const name = nameInput();
    const nameField = field("name", way.newName, name);
    nameField.hidden = name.disabled = true;
    // CLI-95: a new email makes a new account; the person may have one already, by mobile number.
    const newAccount = h("p", { class: "note", hidden: true }, t("newAccountNote"));
    // CLI-121, AUTH-51: the sign-up step: a username, a password, and the other way (an email after SMS, a phone after email).
    const username = h("input", { id: "signup-username", type: "text", dir: "ltr", autocapitalize: "none", autocomplete: "username" });
    const secret = h("input", { id: "signup-password", type: "password", dir: "ltr", autocomplete: "new-password" });
    const other = channel === "sms" ? emailInput() : phoneInput();
    other.id = "signup-other";
    other.required = false;
    const signupFields = h("div", { class: "column", hidden: true },
      h("p", { class: "note" }, t("signupNote")),
      field("signup-username", "username", username),
      field("signup-password", "password", secret),
      field("signup-other", channel === "sms" ? "email" : "phone", other));
    const signup = () => signupFields.hidden ? undefined : {
      username: username.value.trim(), password: secret.value,
      ...(channel === "sms" ? { email: other.value.trim() } : { phone: phoneNumber(other.value) }) };

    // CLI-61: "Send again" is off while the server would refuse it, with the time left on it.
    const again = h("button", { type: "button", class: "small" });
    let timer: ReturnType<typeof setInterval> | undefined;
    function countdown(seconds: number): void {
      clearInterval(timer);
      const end = Date.now() + seconds * 1000;
      const tick = () => {
        const left = (end - Date.now()) / 1000;
        again.disabled = left > 0;
        again.textContent = left > 0 ? `${t("sendAgain")} (${clock(left)})` : t("sendAgain");
        if (left <= 0) clearInterval(timer);
      };
      tick();
      timer = setInterval(tick, 1000);
    }
    again.addEventListener("click", async () => {
      const error = view.querySelector(".error")!;
      error.textContent = "";
      again.disabled = true;
      try {
        countdown((await way.ask(to)).retry_in);
      } catch (failure) {
        error.textContent = failureText(failure);
        countdown(failure instanceof ApiError ? failure.retryAfter : 0);
      }
    });

    // CLI-59: Android Chrome reads the code from the SMS; the user can still type it.
    const reading = new AbortController();
    const view = form(way.title, way.sent, "login", [
      h("p", { dir: "ltr" }, to),
      field("code", "code", code),
      newAccount, nameField, signupFields,
      again,
      h("button", { type: "button", class: "small", onclick: () => open(channel) }, t(way.change)),
    ], async () => {
      reading.abort();
      try {
        loggedIn(await way.verify(to, latinDigits(code.value), name.disabled ? undefined : name.value, signup()));
      } catch (failure) {
        if (!(failure instanceof ApiError && (failure.code === "name_required" || failure.code === "signup_required"))) throw failure;
        nameField.hidden = name.disabled = false;
        newAccount.hidden = channel !== "email";
        if (failure.code === "signup_required") {
          signupFields.hidden = false;
          username.required = secret.required = other.required = true;
        }
        name.focus();
      }
    });
    countdown(sent.retry_in);
    endings.set(view, () => {
      reading.abort();
      clearInterval(timer);
    });
    if (channel === "sms") {
      void readSmsCode(reading.signal).then(sms => {
        if (!sms || reading.signal.aborted) return;
        code.value = latinDigits(sms);
        (view as HTMLFormElement).requestSubmit();
      });
    }
    return view;
  }

  function password(): HTMLElement {
    const login = h("input", { id: "login", type: "text", dir: "ltr", autocapitalize: "none", autocomplete: "username", required: true });
    const secret = h("input", { id: "password", type: "password", dir: "ltr", autocomplete: "current-password", required: true });
    // CLI-112: the eye shows or hides the password; the focus stays where it was.
    const eye = h("button", { type: "button", class: "eye", "aria-controls": "password" });
    const drawEye = () => {
      const shown = secret.type === "text";
      eye.replaceChildren(glyph(shown ? "eyeOff" : "eye"));
      eye.title = t(shown ? "hidePassword" : "showPassword");
      eye.setAttribute("aria-label", eye.title);
      eye.setAttribute("aria-pressed", String(shown));
    };
    eye.addEventListener("click", () => {
      secret.type = secret.type === "password" ? "text" : "password";
      drawEye();
    });
    drawEye();
    // CLI-112: there is no reset by email; a code by SMS logs in, and the password is set again in Login and security.
    const forgot = h("button", { type: "button", class: "small forgot", onclick: () => open("sms") }, t("forgotPassword"));
    return form(null, null, "login", [
      field("login", "loginName", login),
      field("password", "password", h("div", { class: "secret" }, secret, eye), forgot),
    ], async () => loggedIn(await api.passwordLogin(phoneNumber(login.value), secret.value)));
  }

  function dev(): HTMLElement {
    const phone = phoneInput();
    const name = nameInput();
    return form("devLoginTitle", "devLoginNote", "login", [
      field("phone", "phone", phone),
      field("name", "name", name),
      backToChoices(),
    ], async () => loggedIn(await api.devLogin(phoneNumber(phone.value), name.value)));
  }

  /** CLI-59, CLI-61: what a screen still runs (the SMS code request, the countdown), ended when another screen comes. */
  const endings = new WeakMap<HTMLElement, () => void>();
  let leave = (): void => {};

  function show(view: HTMLElement): void {
    leave();
    leave = endings.get(view) ?? (() => {});
    body.replaceChildren(view);
    view.querySelector("input")?.focus();
  }

  /** The development login stays a small link at the bottom. */
  function bottomLinks(mode: Mode | null): void {
    links.replaceChildren(
      ...(mode === "dev" || !settings.dev_login ? [] : [h("button", { type: "button", class: "small", onclick: () => open("dev") }, t("byDevLogin"))]));
  }

  function open(mode: Mode): void {
    show(mode === "dev" ? dev() : askCode(mode));
    bottomLinks(mode);
    foot.hidden = true;
  }

  foot.append(t("noAccount"), " ", h("button", { type: "button", class: "small", onclick: () => open("sms") }, t("signUp")));

  // CLI-92: back from a GitHub login that needs the code (`/?totp=<ticket>`).
  const ticket = totpTicketIn(location.search);
  if (ticket) {
    history.replaceState(null, "", location.pathname);
    show(totpStep(ticket));
    foot.hidden = true;
  } else choices(firstError);
  return h("main", { class: "login" },
    // CLI-112: language and theme in the top corner at the end side, so a visitor picks them before the login.
    h("div", { class: "login-corner" },
      h("button", { type: "button", class: "round lang", title: t("language"), "aria-label": t("language"), onclick: onLanguage },
        glyph("globe")),
      themeButton(theme, t)),
    // CLI-62: the Dalan gate above the card; with the name it is a link home.
    h("h1", { class: "login-head" }, h("a", {
      class: "home",
      href: "/",
      onclick: (event: Event) => {
        event.preventDefault();
        onBack();
      },
    }, h("span", { class: "login-logo" }, gate()), h("span", { class: "brand" }, t("appName")))),
    h("section", { class: "card" }, body, links, foot),
    h("p", { class: "links after" },
      backButton(t("home"), onBack)));
}
