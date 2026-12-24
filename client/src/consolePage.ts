// CLI-199, CLI-200: the product page of Dalan Console (/console). Every sentence comes from the table of what works today
// (openspec change m369, design.md section 1): read the rule there before changing one.
import { linkButton } from "./buttons.ts";
import { h } from "./dom.ts";
import { flow } from "./flow.ts";
import { glyph } from "./icon.ts";
import type { Lang } from "./pages.ts";
import { deviceFrame } from "./shots.ts";
import { scrollStory, words, type StoryStep } from "./story.ts";

interface Part { title: string; text: string }

interface ConsoleText {
  hero: { title: string; glow: string; lead: string; call: string };
  story: { label: string; title: string; steps: StoryStep[] };
  case: { label: string; title: string; lead: string; steps: Part[] };
  safe: { title: string; items: string[] };
  start: { label: string; title: string; steps: Part[] };
  closing: { title: string; glow: string; text: string; call: string };
}

const guide = "/guide/console";

export const consoleText: Record<Lang, ConsoleText> = {
  fa: {
    hero: {
      title: "هوش مصنوعی و کامپیوترتان،",
      glow: "هر جا که هستید",
      lead: "کنسول دالان روی کامپیوتر خودتان اجرا می‌شود. از مرورگر گوشی کار را به Claude و Codex بسپارید، پیشرفتش را ببینید و مشکل برنامه‌هایی را که روی همان کامپیوتر دارید رفع کنید.",
      call: "شروع کنید",
    },
    story: {
      label: "امکانات کنسول",
      title: "از یک درخواست تا کار تمام‌شده",
      steps: [
        {
          shot: "threads", tone: "violet", label: "هدایت هوشمند",
          title: "شما هدف را می‌گویید، کار تقسیم می‌شود",
          text: "خواسته‌تان را در گفت‌وگوی اصلی پروژه بنویسید. کنسول آن را به چند کار تقسیم می‌کند، هر کار را به یک ترد، یعنی یک دستیار جداگانه، می‌سپارد و نتیجه‌ها را به همان گفت‌وگو برمی‌گرداند.",
          points: [
            "مدل هر ترد بر اساس نوع کار و ظرفیت آزاد حساب‌هایتان انتخاب می‌شود",
            "دلیل انتخاب مدل در خود ترد نوشته شده است",
            "هر کار را می‌توانید متوقف کنید، ادامه دهید یا لغو کنید",
          ],
        },
        {
          shot: "models", tone: "amber", label: "مدل‌ها و حساب‌ها",
          title: "Claude، Codex و مدل‌های محلی در یک جا",
          text: "حساب‌های Claude و Codex خودتان و مدل‌های Ollama روی کامپیوترتان را وصل کنید و برای هر گفت‌وگو مدلی را که می‌خواهید بردارید.",
          points: [
            "از هر سرویس چند حساب کنار هم داشته باشید",
            "وسط گفت‌وگو مدل یا حساب را عوض کنید",
            "مدل محلی روی کامپیوتر خودتان اجرا می‌شود",
          ],
        },
        {
          shot: "accounts", tone: "green", label: "مصرف و ادامه‌ی کار",
          title: "مصرف هر حساب را پیش از پر شدن سقف ببینید",
          text: "برای هر حساب Claude و Codex می‌بینید چقدر از سقف پنج‌ساعته و هفتگی مصرف شده و سقف چه زمانی دوباره آزاد می‌شود.",
          points: [
            "گفت‌وگو را با یک لمس به حساب دیگری ببرید، همراه با حرف‌هایی که زده‌اید",
            "گفت‌وگوی طولانی را خلاصه کنید و همان‌جا ادامه دهید",
            "کاری که با پر شدن سقف متوقف شده است، بعد از آزاد شدن آن خودش ادامه پیدا می‌کند",
          ],
        },
        {
          shot: "projects", tone: "blue", label: "تردهای هم‌زمان",
          title: "چند پروژه با هم پیش می‌روند",
          text: "وقتی یک ترد صفحه‌ی اصلی سایت را می‌سازد، ترد دیگری می‌تواند خطای فروشگاه را رفع کند. در فهرست پروژه‌ها می‌بینید هر کدام چند ترد فعال دارد.",
          points: [
            "کارها به ترتیب اولویت و پیش‌نیاز شروع می‌شوند",
            "با راه‌اندازی دوباره‌ی کنسول، صف کارها سر جایش می‌ماند",
          ],
        },
        {
          shot: "new-project", tone: "violet", label: "پروژه و سابقه",
          title: "هر پروژه هدف و سابقه‌ی خودش را دارد",
          text: "هدف، دستورالعمل و پوشه‌های پروژه را یک بار مشخص کنید و کار را از همان‌جا که مانده است ادامه دهید.",
          points: [
            "گفت‌وگوهای قبلی Claude Code و Codex روی این کامپیوتر را پیدا کنید و ادامه دهید",
            "قاعده‌هایی که تأیید می‌کنید در همه‌ی حساب‌ها به خاطر می‌ماند",
            "گفت‌وگوها را جست‌وجو، سنجاق یا بایگانی کنید",
          ],
        },
        {
          shot: "sessions", tone: "amber", label: "گفت‌وگوی عمومی",
          title: "برای هر سؤال دیگری هم گفت‌وگو باز کنید",
          text: "برنامه‌ی سفر، خلاصه‌ی یک جلسه یا پاسخ یک ایمیل به پروژه نیاز ندارد. یک گفت‌وگوی عمومی باز کنید و بپرسید.",
          points: [
            "عکس و فایل بفرستید",
            "مدل و حساب هر گفت‌وگو را خودتان انتخاب کنید",
          ],
        },
        {
          shot: "terminal", tone: "green", label: "ترمینال از راه دور",
          title: "ترمینال کامپیوترتان روی گوشی",
          text: "زبانه‌های واقعی ترمینال را در مرورگر باز کنید: گزارش برنامه را بخوانید، آن را دوباره اجرا کنید و تست بگیرید.",
          points: [
            "در Linux، macOS و Windows با کاربر خودتان اجرا می‌شود",
            "فقط پس از ورود دوباره با کلید عبور باز می‌شود",
            "هوش مصنوعی در پوشه‌های پروژه کار می‌کند و پیش از کار حساس اجازه می‌گیرد",
          ],
        },
        {
          shot: "network", tone: "blue", label: "شبکه و تنظیمات",
          title: "اتصال امن برای Claude و Codex",
          text: "اگر Claude یا Codex در شبکه‌ی شما باز نمی‌شود، مسیرشان را خودتان تعیین کنید: اتصال فعلی سیستم، لینک اتصال خودتان یا سرور Linux خودتان.",
          points: [
            "کنسول سرور شما را از راه SSH آماده می‌کند",
            "بعد از اتصال بررسی می‌کند که Claude و Codex پاسخ می‌دهند",
            "مدل‌ها، حافظه، افزونه‌ها و دستگاه‌ها هم صفحه‌ی تنظیمات خود را دارند",
          ],
        },
      ],
    },
    case: {
      label: "دالان و کنسول کنار هم",
      title: "بیرون هستید و فروشگاهتان خطا می‌دهد",
      lead: "سایت یا بات شما روی کامپیوتر خانه اجرا می‌شود و دالان آن را با یک آدرس ثابت به کاربران می‌رساند. کنسول هم روی همان کامپیوتر است؛ پس همان‌جایی را باز می‌کنید که مشکل پیش آمده است.",
      steps: [
        { title: "علت را پیدا کنید", text: "کد تخفیف مبلغ را اشتباه حساب می‌کند. کنسول را روی گوشی با کلید عبور باز کنید و از دستیار بخواهید علت را پیدا کند، یا خودتان گزارش برنامه را در ترمینال بخوانید." },
        { title: "رفعش کنید", text: "دستیار کد را اصلاح می‌کند و تست‌ها را اجرا می‌کند. تغییرها را در همان گفت‌وگو می‌بینید." },
        { title: "نسخه‌ی جدید را اجرا کنید", text: "از دستیار بخواهید فروشگاه را به‌روز کند، یا دستورش را خودتان در ترمینال بزنید." },
        { title: "نتیجه را ببینید", text: "آدرس فروشگاه را در همان گوشی باز کنید. مبلغ درست است و کاربران هم همان نسخه را می‌بینند." },
      ],
    },
    safe: {
      title: "فقط خودتان وارد می‌شوید",
      items: [
        "ورود با کلید عبور شما: اثر انگشت، چهره یا PIN",
        "کنسول به کامپیوتر خودش قفل است",
        "حساب‌های هوش مصنوعی به‌صورت رمزشده روی کامپیوترتان می‌مانند",
        "سابقه‌ی گفت‌وگوها از فایل‌های کامپیوتر خودتان خوانده می‌شود",
      ],
    },
    start: {
      label: "راه‌اندازی",
      title: "چهار قدم تا اولین گفت‌وگو",
      steps: [
        { title: "دالان را نصب کنید", text: "یک خط دستور برای Linux، Raspberry Pi، macOS یا Windows." },
        { title: "کنسول را روشن کنید", text: "یک دستور آدرسش را نگه می‌دارد و آن را همراه کامپیوتر اجرا می‌کند." },
        { title: "کلید عبور بسازید", text: "لینک را باز کنید یا کد QR را با گوشی بخوانید." },
        { title: "هوش مصنوعی را وصل کنید", text: "حساب Claude یا Codex را اضافه کنید و اولین پیام را بفرستید." },
      ],
    },
    closing: {
      title: "کامپیوترتان در خانه می‌ماند،",
      glow: "کارتان همراه شماست",
      text: "راهنما شما را از نصب تا اولین گفت‌وگو روی گوشی همراهی می‌کند.",
      call: "نصب کنسول",
    },
  },
  en: {
    hero: {
      title: "Your AI and your computer,",
      glow: "wherever you are",
      lead: "Dalan Console runs on your own computer. From your phone's browser, hand work to Claude and Codex, watch it move, and fix the apps you run on that same computer.",
      call: "Get started",
    },
    story: {
      label: "What the console does",
      title: "From one request to finished work",
      steps: [
        {
          shot: "threads", tone: "violet", label: "Orchestration",
          title: "You name the goal, the work gets split",
          text: "Write what you want in the main chat of a project. The console splits it into tasks, hands each one to a thread, an assistant of its own, and brings the results back to the same chat.",
          points: [
            "Each thread gets its model by the kind of task and the room left in your accounts",
            "The thread itself says why it got that model",
            "Stop, continue or cancel any task",
          ],
        },
        {
          shot: "models", tone: "amber", label: "Models and accounts",
          title: "Claude, Codex and local models in one place",
          text: "Connect your own Claude and Codex accounts and the Ollama models on your computer, then pick the model you want for each chat.",
          points: [
            "Keep several accounts of each provider side by side",
            "Change the model or the account in the middle of a chat",
            "A local model runs on your own computer",
          ],
        },
        {
          shot: "accounts", tone: "green", label: "Usage and continuity",
          title: "See each limit before you reach it",
          text: "For every Claude and Codex account you see how much of the five-hour and weekly limits is used, and when they reset.",
          points: [
            "Move a chat to another account with one press, conversation included",
            "Summarize a long chat and carry on in the same place",
            "Work that stopped at a limit goes on by itself after the reset",
          ],
        },
        {
          shot: "projects", tone: "blue", label: "Threads at the same time",
          title: "Several projects move together",
          text: "While one thread builds the home page of your site, another can fix a bug in your shop. The project list shows how many threads each one has at work.",
          points: [
            "Tasks start by priority, and after the tasks they depend on",
            "The queue is still there after the console restarts",
          ],
        },
        {
          shot: "new-project", tone: "violet", label: "Projects and history",
          title: "Every project keeps its goal and its past",
          text: "Set a project's goal, instructions and folders once, and pick the work up where you left it.",
          points: [
            "Find earlier Claude Code and Codex chats of this computer and continue them",
            "Rules you approve are remembered in every account",
            "Search, pin or archive your chats",
          ],
        },
        {
          shot: "sessions", tone: "amber", label: "General chat",
          title: "Open a chat for any other question",
          text: "A trip plan, a meeting summary or a reply to an email needs no project. Open a general chat and ask.",
          points: [
            "Send photos and files",
            "Choose the model and the account of each chat",
          ],
        },
        {
          shot: "terminal", tone: "green", label: "Remote terminal",
          title: "Your computer's terminal, on your phone",
          text: "Open real terminal tabs in the browser: read your app's log, start it again and run the tests.",
          points: [
            "Runs as your own user on Linux, macOS and Windows",
            "It opens only after a fresh login with your passkey",
            "The AI works in your project folders and asks before a risky step",
          ],
        },
        {
          shot: "network", tone: "blue", label: "Network and settings",
          title: "Secure Connection for Claude and Codex",
          text: "If Claude or Codex does not open on your network, choose the way they connect: the connection your system already has, your own connection link or your own Linux server.",
          points: [
            "The console prepares your server over SSH",
            "Once connected, it checks that Claude and Codex answer",
            "Models, memory, plugins and devices have their own settings pages",
          ],
        },
      ],
    },
    case: {
      label: "Dalan and the console together",
      title: "You are out, and your shop has a bug",
      lead: "Your site or bot runs on the computer at home, and Dalan brings it to your users at a fixed address. The console runs on that same computer, so you open the very place where the problem is.",
      steps: [
        { title: "Find the cause", text: "The discount code gives a wrong total. Open the console on your phone with your passkey and ask the assistant to find out why, or read the app's log in the terminal yourself." },
        { title: "Fix it", text: "The assistant corrects the code and runs the tests. You see the changes in the same chat." },
        { title: "Run the new version", text: "Ask the assistant to update the shop, or type the command in the terminal yourself." },
        { title: "Check the result", text: "Open the shop's address on the same phone. The total is right, and your users see the same version." },
      ],
    },
    safe: {
      title: "Only you get in",
      items: [
        "Login with your own passkey: fingerprint, face or PIN",
        "The console is locked to its own computer",
        "Your AI accounts stay sealed on your computer",
        "Chat history is read from your computer's own files",
      ],
    },
    start: {
      label: "Setup",
      title: "Four steps to your first chat",
      steps: [
        { title: "Install Dalan", text: "One line for Linux, Raspberry Pi, macOS or Windows." },
        { title: "Turn the console on", text: "One command keeps its address and starts it with the computer." },
        { title: "Make your passkey", text: "Open the link, or scan the QR code with your phone." },
        { title: "Connect your AI", text: "Add your Claude or Codex account and send the first message." },
      ],
    },
    closing: {
      title: "Your computer stays home,",
      glow: "your work comes along",
      text: "The guide takes you from the install to the first chat on your phone.",
      call: "How to Install",
    },
  },
};

export interface ConsolePageContext {
  lang: Lang;
  /** Goes to an address of the site without a page load. */
  go(path: string): void;
  /** A number in the page's digits. */
  n(value: number): string;
}

/** The parts of the page, top to bottom. */
export function consolePage({ lang, go, n }: ConsolePageContext): HTMLElement[] {
  const text = consoleText[lang];
  const say = (value: string) => words(lang, value);
  const label = (value: string) => h("span", { class: "label" }, value);
  const title = (value: string) => h("h2", { class: "landing-title" }, ...say(value));
  const call = (value: string) => h("div", { class: "row" }, linkButton(guide, value, { go, variant: "primary" }));
  return [
    h("section", { class: "hero" },
      h("h2", {}, text.hero.title, h("br"), h("span", { class: "accent" }, text.hero.glow)),
      h("p", { class: "lead" }, ...say(text.hero.lead)),
      call(text.hero.call),
      h("div", { class: "device-pair" }, deviceFrame("desktop-threads", lang), deviceFrame("threads-list", lang))),
    h("section", { class: "story" }, label(text.story.label), title(text.story.title), scrollStory(text.story.steps, lang)),
    h("section", { class: "case" },
      h("div", { class: "case-text" }, label(text.case.label), title(text.case.title), h("p", {}, ...say(text.case.lead)),
        flow(text.case.steps.map(step => ({ title: step.title, body: [h("p", {}, ...say(step.text))] })), n)),
      deviceFrame("chat", lang)),
    h("section", { class: "security" }, title(text.safe.title),
      h("ul", { class: "ticks" }, ...text.safe.items.map(item => h("li", {}, glyph("tick"), h("span", {}, ...say(item)))))),
    h("section", { class: "start" }, label(text.start.label), title(text.start.title),
      h("ol", { class: "start-steps" }, ...text.start.steps.map((step, i) => h("li", {},
        h("div", { class: "card-head" }, h("span", { class: "flow-num", "aria-hidden": "true" }, n(i + 1)), h("h3", {}, step.title)),
        h("p", {}, ...say(step.text)))))),
    h("section", { class: "cta" },
      h("h2", {}, text.closing.title, h("br"), h("span", { class: "accent" }, text.closing.glow)),
      h("p", {}, text.closing.text),
      call(text.closing.call)),
  ];
}
