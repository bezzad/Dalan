// CLI-162, CLI-200: the words of the console guide, per language. Every sentence comes from the code of the agent, the console and the
// passkey page (openspec change m369, design.md sections 1 and 2): read them again before changing one. `…` in backticks is code;
// a `quote` is a message as the program prints it, and a test looks for it in the code.
import { passkeyLinkCommand, serviceCommands } from "./appGuide.ts";
import type { Lang } from "./pages.ts";

/** One step: what it needs, what to do and what to expect. */
export interface StepText { title: string; needs?: string; text: string[]; result: string }

/** `command` stands under the text; "setup" is the setup command with the name the person chose. */
export interface HelpItem { title: string; quote?: string; text: string; command?: string }

/** The system the person picked: a few sentences follow it (design.md section 2). */
export interface GuideFacts { windows: boolean; macos: boolean }

export interface ConsoleGuideText {
  needs: string;
  result: string;
  consoleName: string;
  keyNote: string;
  ready: string;
  addressLater: string;
  account: StepText;
  address: StepText;
  install: StepText;
  key: StepText;
  setup: StepText;
  passkey: StepText;
  open: StepText;
  ai: StepText & { claude: string; codex: string; local: string; after: string };
  secure: StepText;
  phone: StepText & { alone: string };
  project: StepText;
  check: { title: string; chat: { title: string; text: string; ask: string; result: string }; terminal: { title: string; text: string; result: string } };
  helpTitle: string;
  help: HelpItem[];
  questionsTitle: string;
  questions: HelpItem[];
}

const fa = ({ windows, macos }: GuideFacts): ConsoleGuideText => ({
  needs: "پیش‌نیاز",
  result: "نتیجه",
  consoleName: "نام کنسول",
  keyNote: "کلید فقط همین یک بار نمایش داده می‌شود. مثل رمز عبور از آن نگهداری کنید.",
  ready: "حساب شما آماده است",
  addressLater: "آدرس کنسول همیشه در صفحه‌ی «کنسول‌های من» هم هست.",
  account: {
    title: "وارد دالان شوید",
    text: ["وارد حساب خود شوید یا با شماره‌ی موبایل یک حساب بسازید. پیش از گرفتن آدرس اختصاصی، شماره‌ی موبایلتان باید یک بار با کد پیامکی تأیید شود."],
    result: "نام پیشنهادی کنسول و دستورهای مخصوص شما در مرحله‌های بعد نمایش داده می‌شوند.",
  },
  address: {
    title: "برای کنسول یک آدرس انتخاب کنید",
    text: ["کنسول شما آدرس اختصاصی خودش را دارد و آن را در هر مرورگری باز می‌کنید. یک نام کوتاه بنویسید؛ این نام، ابتدای آدرس می‌شود."],
    result: "نام شما در دستورهای این صفحه قرار می‌گیرد. با اجرای دستور راه‌اندازی، آدرس به نام شما ثبت می‌شود.",
  },
  install: {
    title: "دالان را روی کامپیوتر نصب کنید",
    needs: "کامپیوتری که بتوانید روشن نگه دارید: Linux، Raspberry Pi، macOS یا Windows، همگی ۶۴ بیتی. کنسول و پروژه‌هایتان روی همین کامپیوتر می‌مانند.",
    text: [windows
      ? "روی همان کامپیوتر PowerShell را باز کنید و این خط را با حساب کاربری خودتان اجرا کنید، نه با Administrator."
      : "روی همان کامپیوتر ترمینال را باز کنید و این خط را با حساب کاربری خودتان اجرا کنید، نه با root."],
    result: "در پایان، عبارت `Installed:` را می‌بینید. سپس یک پنجره‌ی جدید ترمینال باز کنید تا دستور `dalan` شناخته شود.",
  },
  key: {
    title: "کامپیوتر را به حساب خود وصل کنید",
    needs: "حساب دالان با شماره‌ی تأییدشده",
    text: ["برای این کامپیوتر یک کلید بسازید و دستور ورود را در ترمینال همان کامپیوتر اجرا کنید. کلید روی کامپیوتر ذخیره می‌شود و این کار فقط یک بار لازم است."],
    result: "ترمینال عبارت `Key saved in` و محل ذخیره‌ی کلید را نشان می‌دهد.",
  },
  setup: {
    title: "کنسول را نصب و اجرا کنید",
    needs: windows ? "پوشه‌ی اولین پروژه و اجازه‌ی Administrator روی این کامپیوتر" : "پوشه‌ی اولین پروژه و رمز عبور همین کامپیوتر",
    text: [
      "در ترمینال به پوشه‌ی پروژه بروید و فقط همین یک دستور را اجرا کنید. این دستور آدرس را برای شما ثبت می‌کند، پوشه را به‌عنوان اولین پروژه اضافه می‌کند، کنسول را راه می‌اندازد و آن را به همین کامپیوتر قفل می‌کند.",
      windows
        ? "ویندوز در یک پنجره اجازه‌ی Administrator می‌خواهد؛ آن را تأیید کنید. به این ترتیب فقط خودتان می‌توانید کنسول را قفل کنید."
        : "ترمینال رمز کامپیوتر (`sudo`) را می‌پرسد تا فقط خودتان بتوانید کنسول را قفل کنید. هنگام نوشتن رمز چیزی نمایش داده نمی‌شود.",
      windows || macos ? "از این به بعد، هر بار وارد حساب کاربری کامپیوتر شوید، کنسول خودکار اجرا می‌شود." : "از این به بعد، با هر بار روشن شدن کامپیوتر، کنسول خودکار اجرا می‌شود.",
    ],
    result: "ترمینال عبارت `The console is locked to this computer.` و بعد یک لینک یک‌بارمصرف با کد QR نشان می‌دهد.",
  },
  passkey: {
    title: "کلید عبور بسازید",
    needs: windows
      ? "برای ساختن کلید روی همین کامپیوتر، ابتدا برای ویندوز PIN بگذارید: `Settings > Accounts > Sign-in options > PIN`. بعد Windows Hello را انتخاب کنید."
      : "گوشی یا کامپیوتری که با اثر انگشت، چهره یا رمز باز می‌شود",
    text: [
      "کلید عبور (passkey) جای رمز را می‌گیرد و کنسول فقط با آن باز می‌شود. لینک ترمینال را روی همین کامپیوتر باز کنید یا کد QR آن را با گوشی اسکن کنید.",
      "دکمه‌ی «ساختن کلید عبور» را بزنید و با اثر انگشت، چهره یا رمز دستگاه تأیید کنید. لینک فقط یک بار و تا چند دقیقه کار می‌کند.",
    ],
    result: "کلید عبور ساخته می‌شود و کنسول روی همان دستگاه باز می‌شود.",
  },
  open: {
    title: "کنسول را باز کنید و وارد شوید",
    needs: "دستگاهی که کلید عبور را روی آن ساخته‌اید",
    text: ["آدرس کنسول را در مرورگر باز کنید و «ورود» را بزنید. دستگاه اثر انگشت، چهره یا رمز آن را می‌خواهد."],
    result: "کنسول با چهار بخش پروژه‌ها، گفت‌وگو، ترمینال و تنظیمات باز می‌شود.",
  },
  ai: {
    title: "حساب هوش مصنوعی خود را اضافه کنید",
    needs: "حساب Claude یا Codex خودتان. کنسول با همان اشتراک یا کلیدی کار می‌کند که از قبل دارید.",
    text: [
      "در کنسول «تنظیمات › اکانت‌های AI» را باز کنید و «افزودن حساب هوش مصنوعی» را بزنید. یک نام کوتاه انگلیسی مثل `personal` بنویسید و سرویس را انتخاب کنید.",
      windows
        ? "اگر برنامه‌ی آن سرویس روی کامپیوتر نباشد، دکمه‌ی «صفحهٔ دانلود» صفحه‌ی رسمی آن را باز می‌کند."
        : "اگر برنامه‌ی آن سرویس روی کامپیوتر نباشد، دکمه‌ی «نصب» آن را با نصب‌کننده‌ی رسمی خودش نصب می‌کند.",
    ],
    claude: "برای Claude این دستور را در ترمینال اجرا کنید، وارد حسابتان شوید و توکنی را که می‌دهد در فرم بنویسید:",
    codex: "برای Codex با حساب ChatGPT و یک کد وارد شوید یا کلید API خود را بنویسید.",
    local: "اگر Ollama روی کامپیوتر باشد، مدل‌هایش خودکار در کنسول دیده می‌شوند.",
    after: "بعد از افزودن، همه‌ی حساب‌ها را کنار هم می‌بینید و یکی را برای گفت‌وگوهای جدید انتخاب می‌کنید.",
    result: "حساب با مقدار مصرف پنج‌ساعته و هفتگی‌اش در فهرست دیده می‌شود.",
  },
  secure: {
    title: "اتصال امن (اختیاری)",
    needs: "لینک اتصال یا سرور خودتان، اگر می‌خواهید از آن استفاده کنید",
    text: [
      "این مرحله فقط وقتی لازم است که Claude یا Codex از کامپیوتر شما باز نمی‌شود. در کنسول «تنظیمات › شبکه» را باز کنید و «اتصال جدید» را بزنید.",
      "می‌توانید از اتصال فعلی سیستم استفاده کنید، لینک اتصال خودتان را بنویسید یا سرور Linux خودتان (Debian یا Ubuntu) را معرفی کنید تا کنسول آن را آماده کند. فقط Claude و Codex از اتصال امن استفاده می‌کنند.",
    ],
    result: "کنسول بررسی می‌کند که Claude و Codex پاسخ می‌دهند و نتیجه را در همان صفحه نشان می‌دهد.",
  },
  phone: {
    title: "کنسول را روی گوشی باز کنید",
    needs: "کنسولِ باز روی دستگاهی که کلید عبور دارد",
    text: [
      "آدرس کنسول روی همه‌ی دستگاه‌ها یکی است، اما هر دستگاه جدید یک بار باید اضافه شود. در کنسول «تنظیمات › دستگاه‌ها» را باز کنید، «افزودن دستگاه» را بزنید و کد QR را با گوشی اسکن کنید. این کد یک‌بارمصرف است و تا ۵ دقیقه اعتبار دارد.",
      "بعد در منوی مرورگر گوشی «Add to Home Screen» را انتخاب کنید تا کنسول مثل یک برنامه باز شود.",
    ],
    alone: windows
      ? "دستگاهی با کلید عبور در دسترس ندارید؟ این دستور را روی کامپیوتر کنسول اجرا و اجازه‌ی Administrator را تأیید کنید. یک لینک و کد QR جدید می‌گیرید:"
      : "دستگاهی با کلید عبور در دسترس ندارید؟ این دستور را روی کامپیوتر کنسول اجرا کنید و رمز همان کامپیوتر (`sudo`) را بنویسید. یک لینک و کد QR جدید می‌گیرید:",
    result: "کنسول روی گوشی با اثر انگشت، چهره یا رمز گوشی باز می‌شود.",
  },
  project: {
    title: "اولین پروژه و گفت‌وگو را شروع کنید",
    needs: "یک حساب هوش مصنوعی و پوشه‌ی پروژه روی کامپیوتر",
    text: [
      "پوشه‌ی مرحله‌ی راه‌اندازی، اولین پروژه‌ی شماست. برای پروژه‌ی دیگر، در «پروژه‌ها» دکمه‌ی «پروژهٔ جدید» را بزنید و نام، هدف و مسیر کامل پوشه را بنویسید. هوش مصنوعی روی پوشه‌هایی کار می‌کند که خودتان اضافه کرده‌اید.",
      "پروژه را باز کنید و اولین درخواستتان را بنویسید. برای سؤالی که به پروژه‌ای مربوط نیست، از «گفت‌وگو › گفت‌وگوی جدید» استفاده کنید.",
    ],
    result: "پروژه با گفت‌وگوی اصلی خودش باز می‌شود.",
  },
  check: {
    title: "بررسی کنید که همه‌چیز کار می‌کند",
    chat: {
      title: "با یک پیام",
      text: "این پیام را در گفت‌وگوی یک پروژه بفرستید. هیچ فایلی را تغییر نمی‌دهد:",
      ask: "الان در کدام پوشه هستی؟ فایل‌های آن را فهرست کن و چیزی را تغییر نده.",
      result: "در پاسخ، نام پوشه‌ی پروژه و فایل‌هایش را می‌بینید.",
    },
    terminal: {
      title: "با ترمینال",
      text: "بخش «ترمینال» را باز کنید، یک بار دیگر با کلید عبور تأیید کنید و این دستور را اجرا کنید:",
      result: "عبارت `Service: installed` و آدرس کنسول با وضعیت `online` نمایش داده می‌شود.",
    },
  },
  helpTitle: "اگر مشکلی پیش آمد",
  help: [
    { title: "ترمینال دستور dalan را نمی‌شناسد", text: "پنجره‌ی ترمینال را ببندید و یک پنجره‌ی جدید باز کنید. اگر باز هم شناخته نشد، دستور نصب را یک بار دیگر اجرا کنید." },
    { title: "هنوز با کلید وارد نشده‌اید", quote: "Log in first: dalan login <key>", text: "مرحله‌ی اتصال کامپیوتر به حساب جا مانده است. یک کلید بسازید و دستور ورود را اجرا کنید." },
    { title: "دالان کلید را قبول نمی‌کند", quote: "Dalan did not accept your key.", text: "کلید حذف شده یا ناقص کپی شده است. در همین صفحه یک کلید جدید بسازید و دستور ورود را با آن اجرا کنید." },
    { title: "دستور با root اجرا شده است", quote: "Run it as your own user, not as root.", text: "دستور راه‌اندازی را بدون sudo و با حساب کاربری خودتان اجرا کنید. خود دستور هر وقت لازم باشد رمز را می‌پرسد." },
    { title: "نام کنسول آزاد نیست", quote: "belongs to another builder. Choose another name.", text: "شخص دیگری این نام را گرفته است. در مرحله‌ی آدرس نام دیگری بنویسید و دستور جدید را اجرا کنید." },
    { title: "کنسول به کامپیوتر قفل نشد", quote: "The console is not locked to this computer", text: "رمز یا اجازه‌ی Administrator داده نشده است. همان دستور را دوباره اجرا و این بار آن را تأیید کنید. آدرس کنسول عوض نمی‌شود.", command: "setup" },
    { title: "یک کد شش‌رقمی می‌بینید", quote: "Your console is locked to another computer, or you already have a passkey.", text: "از قبل کلید عبور دارید و باید این کامپیوتر را تأیید کنید. کنسول یا صفحه‌ی «افزودن دستگاه» را روی دستگاهی که کلید عبور دارد باز کنید و کد را همان‌جا بنویسید." },
    { title: "لینک کلید عبور باز نمی‌شود", quote: "این پیوند قبلاً استفاده شده یا مهلت آن تمام شده است.", text: "هر لینک فقط یک بار و تا چند دقیقه کار می‌کند. روی کامپیوتر کنسول یک لینک جدید بگیرید:", command: passkeyLinkCommand },
    { title: "ویندوز گزینه‌ی Windows Hello را نشان نمی‌دهد", text: "ابتدا در `Settings > Accounts > Sign-in options` برای ویندوز PIN بگذارید و بعد لینک را دوباره باز کنید." },
    { title: "آدرس کنسول می‌گوید کامپیوتر خاموش است", quote: "The computer of this site is off or not connected to Dalan.", text: "ببینید کامپیوتر روشن و به اینترنت وصل باشد و به خواب نرفته باشد. اگر روشن است، سرویس دالان را روی آن دوباره راه بیندازید:", command: serviceCommands.restart },
    { title: "کامپیوتر به دالان وصل نمی‌شود", quote: "Cannot reach Dalan", text: "اینترنت کامپیوتر را بررسی کنید و دستور را دوباره اجرا کنید. وضعیت را با این دستور می‌بینید:", command: serviceCommands.status },
    { title: "Claude یا Codex پاسخ نمی‌دهد", text: "اگر سایت آن‌ها هم روی کامپیوتر باز نمی‌شود، مرحله‌ی «اتصال امن» را انجام دهید. در غیر این صورت، در «تنظیمات › اکانت‌های AI» ببینید حساب هنوز وارد است." },
    { title: "سقف مصرف حساب پر شده است", quote: "Usage limit reached", text: "ساعت آزاد شدن سقف کنار همین پیام نوشته شده است. تا آن زمان صبر کنید یا برای ادامه‌ی همان گفت‌وگو حساب دیگری انتخاب کنید." },
    { title: "ترمینال دوباره ورود می‌خواهد", quote: "Opening the shell needs a fresh login.", text: "ترمینال برای امنیت بیشتر، یک بار دیگر تأیید می‌خواهد. دکمه‌ی «ورود دوباره» را بزنید و با کلید عبور تأیید کنید." },
  ],
  questionsTitle: "پرسش‌های متداول کنسول",
  questions: [
    { title: "کامپیوتر باید همیشه روشن باشد؟", text: "تا وقتی کامپیوتر روشن و آنلاین باشد، کنسول کار می‌کند. بعد از روشن شدن دوباره، کنسول هم خودکار اجرا می‌شود؛ در macOS و Windows، همین که وارد حساب کاربری کامپیوتر شوید." },
    { title: "چه کسی می‌تواند کنسول من را باز کند؟", text: "فقط دستگاهی که کلید عبور شما را دارد. در «تنظیمات › دستگاه‌ها» فهرست این دستگاه‌ها را می‌بینید." },
    { title: "گوشی‌ام را گم کرده‌ام، چه کار کنم؟", text: "کنسول را روی دستگاه دیگری باز کنید و در «تنظیمات › دستگاه‌ها» کنار گوشی گم‌شده «لغو دسترسی» را بزنید. اگر دستگاه دیگری ندارید، روی کامپیوتر کنسول لینک جدید بگیرید و اول دستگاه جدید را اضافه کنید.", command: passkeyLinkCommand },
    { title: "گفت‌وگوها و کدهایم کجا می‌مانند؟", text: "روی کامپیوتر خودتان. گفت‌وگوها از فایل‌های روی همان کامپیوتر خوانده می‌شوند. پیام‌هایی که می‌نویسید به سرویس هوش مصنوعی انتخابی شما فرستاده می‌شوند." },
    { title: "برای هوش مصنوعی باید جداگانه پول بدهم؟", text: "کنسول از حساب خودتان در Claude یا Codex استفاده می‌کند و هزینه و سقف مصرف همان حساب برقرار است. مدل‌های محلی Ollama روی کامپیوتر خودتان اجرا می‌شوند." },
    { title: "کنسول چطور به‌روز می‌شود؟", text: "نسخه‌ی جدید خودکار دریافت می‌شود و وقتی کنسول بیکار باشد نصب می‌شود." },
  ],
});

const en = ({ windows, macos }: GuideFacts): ConsoleGuideText => ({
  needs: "You need",
  result: "You should see",
  consoleName: "Console name",
  keyNote: "The key shows only this once. Keep it like a password.",
  ready: "Your account is ready",
  addressLater: "The address of your console is always in My consoles too.",
  account: {
    title: "Log in to Dalan",
    text: ["Log in, or sign up with your mobile number. Your number must be confirmed once with a code by SMS before you can have an address of your own."],
    result: "The next steps show a free name for your console and the commands made for you.",
  },
  address: {
    title: "Choose an address for your console",
    text: ["Your console has its own address, and you open it in any browser. Write a short name: it becomes the first part of the address."],
    result: "Your name in the commands of this page. The setup command then keeps the address for you.",
  },
  install: {
    title: "Install Dalan on the computer",
    needs: "A computer you can leave on: Linux, Raspberry Pi, macOS or Windows, all 64-bit. The console and your projects stay on it.",
    text: [windows
      ? "Open PowerShell on that computer and run this line as your own user, not as Administrator."
      : "Open a terminal on that computer and run this line as your own user, not as root."],
    result: "`Installed:` at the end. Then open a new terminal window, so the command `dalan` is found.",
  },
  key: {
    title: "Connect the computer to your account",
    needs: "A Dalan account with a confirmed number",
    text: ["Make a key for this computer and run the login command in its terminal. The computer keeps the key, so you do this only once."],
    result: "`Key saved in` and the place of the file.",
  },
  setup: {
    title: "Install and start the console",
    needs: windows ? "The folder of your first project, and Administrator permission on this computer" : "The folder of your first project, and the password of this computer",
    text: [
      "In the terminal, go to the folder of the project and run only this one command. It keeps the address for you, adds the folder as your first project, starts the console and locks it to this computer.",
      windows
        ? "Windows asks for Administrator permission in a window: allow it. This way only you can lock the console."
        : "The terminal asks for the password of the computer (`sudo`), so only you can lock the console. Nothing shows while you type it.",
      windows || macos ? "From now on the console starts by itself each time you log in to the computer." : "From now on the console starts by itself each time the computer starts.",
    ],
    result: "`The console is locked to this computer.` and then a one-time link with a QR code.",
  },
  passkey: {
    title: "Make your passkey",
    needs: windows
      ? "To make it on this computer, first set a PIN for Windows: Settings > Accounts > Sign-in options > PIN. Then choose Windows Hello."
      : "A phone or computer that opens with a fingerprint, your face or a PIN",
    text: [
      "The passkey takes the place of a password, and only it opens the console. Open the link of the terminal on this computer, or scan its QR code with your phone.",
      "Press “Make the passkey” and confirm with your fingerprint, face or PIN. The link works once, for a few minutes.",
    ],
    result: "The passkey is made, and the console opens on that device.",
  },
  open: {
    title: "Open the console and log in",
    needs: "The device you made the passkey on",
    text: ["Open the address of your console in the browser and press “Log in”. The device asks for your fingerprint, face or PIN."],
    result: "The console with its four parts: Projects, Chat, Terminal and Settings.",
  },
  ai: {
    title: "Add your AI account",
    needs: "Your own Claude or Codex account. The console works with the subscription or key you already have.",
    text: [
      "In the console open Settings > AI accounts and press “Add AI account”. Write a short name like `personal` and choose the service.",
      windows
        ? "If the program of that service is not on the computer, the button “Download page” opens its official page."
        : "If the program of that service is not on the computer, the button “Install” installs it with its own official installer.",
    ],
    claude: "For Claude, run this in a terminal, log in to your account, and paste the token it gives into the form:",
    codex: "For Codex, sign in with your ChatGPT account and a code, or paste your API key.",
    local: "If Ollama is on the computer, its models show in the console by themselves.",
    after: "Then you see all your accounts side by side, and pick the one for new chats.",
    result: "The account in the list, with what is used of its five-hour and weekly limits.",
  },
  secure: {
    title: "Secure Connection (optional)",
    needs: "Your own connection link or server, if you want to use one",
    text: [
      "You need this only when Claude or Codex does not open from your computer. In the console open Settings > Network and press “New connection”.",
      "Use the connection your system already has, paste your own connection link, or give your own Linux server (Debian or Ubuntu) and the console prepares it. Only Claude and Codex use the Secure Connection.",
    ],
    result: "The console checks that Claude and Codex answer, and shows the result on the same page.",
  },
  phone: {
    title: "Open the console on your phone",
    needs: "The console open on a device that has your passkey",
    text: [
      "The address is the same on every device, but each new device is added once. In the console open Settings > Devices, press “Add a device” and scan the QR code with the phone. The code works once, for 5 minutes.",
      "Then choose “Add to Home Screen” in the menu of the phone's browser, and the console opens like an app.",
    ],
    alone: windows
      ? "No device with your passkey at hand? Run this on the computer of the console and allow the Administrator window. You get a new link and QR code:"
      : "No device with your passkey at hand? Run this on the computer of the console and type its password (`sudo`). You get a new link and QR code:",
    result: "The console opens on the phone with your fingerprint, face or PIN.",
  },
  project: {
    title: "Start your first project and chat",
    needs: "An AI account, and the folder of the project on the computer",
    text: [
      "The folder of the setup step is your first project. For another one, press “New project” in Projects and write a name, a goal and the full path of the folder. The AI works on the folders you add yourself.",
      "Open the project and write your first request. For a question about no project, use Chat > New chat.",
    ],
    result: "The project opens with its own main chat.",
  },
  check: {
    title: "Check that everything works",
    chat: {
      title: "With one message",
      text: "Send this message in the chat of a project. It changes no file:",
      ask: "Which folder are you in now? List its files and change nothing.",
      result: "The answer names the folder of the project and its files.",
    },
    terminal: {
      title: "With the terminal",
      text: "Open Terminal, confirm once more with your passkey, and run this command:",
      result: "`Service: installed`, and the address of your console with `online`.",
    },
  },
  helpTitle: "If something goes wrong",
  help: [
    { title: "The terminal does not know the command dalan", text: "Close the terminal window and open a new one. If it is still not found, run the install line once more." },
    { title: "You are not logged in with a key yet", quote: "Log in first: dalan login <key>", text: "The step that connects the computer to your account was left out. Make a key and run the login command." },
    { title: "Dalan does not take the key", quote: "Dalan did not accept your key.", text: "The key was deleted, or it was copied only in part. Make a new key on this page and run the login command with it." },
    { title: "The command was run as root", quote: "Run it as your own user, not as root.", text: "Run the setup command without sudo, as your own user. It asks for the password itself when it needs it." },
    { title: "The name of the console is taken", quote: "belongs to another builder. Choose another name.", text: "Someone else has this name. Write another one in the address step and run the new command." },
    { title: "The console was not locked to the computer", quote: "The console is not locked to this computer", text: "The password or the Administrator permission was not given. Run the same command again and confirm it this time. The address stays the same.", command: "setup" },
    { title: "You see a six-digit code", quote: "Your console is locked to another computer, or you already have a passkey.", text: "You have a passkey already, and this computer needs your approval. Open the console or its “Add a device” page on a device with your passkey and type the code there." },
    { title: "The passkey link does not open", quote: "This link was used or is too old.", text: "Each link works once, for a few minutes. Get a new one on the computer of the console:", command: passkeyLinkCommand },
    { title: "Windows does not offer Windows Hello", text: "First set a PIN for Windows in Settings > Accounts > Sign-in options, then open the link again." },
    { title: "The address says the computer is off", quote: "The computer of this site is off or not connected to Dalan.", text: "See that the computer is on, online and not asleep. If it is, start the Dalan service on it again:", command: serviceCommands.restart },
    { title: "The computer cannot connect to Dalan", quote: "Cannot reach Dalan", text: "Check the internet of the computer and run the command again. This command shows the state:", command: serviceCommands.status },
    { title: "Claude or Codex does not answer", text: "If their sites do not open on the computer either, do the step “Secure Connection”. If they do, look in Settings > AI accounts whether the account is still signed in." },
    { title: "The account reached its usage limit", quote: "Usage limit reached", text: "The time of the reset is beside this message. Wait until then, or choose another account and go on in the same chat." },
    { title: "The terminal asks for a login again", quote: "Opening the shell needs a fresh login.", text: "The terminal wants a fresh confirmation, to keep the computer safe. Press “Log in again” and confirm with your passkey." },
  ],
  questionsTitle: "Questions about the console",
  questions: [
    { title: "Must the computer always be on?", text: "The console works while the computer is on and online. After a restart the console starts by itself too; on macOS and Windows, as soon as you log in to the computer." },
    { title: "Who can open my console?", text: "Only a device that has your passkey. Settings > Devices lists these devices." },
    { title: "I lost my phone. What now?", text: "Open the console on another device and press “Revoke” beside the lost phone in Settings > Devices. With no other device, get a new link on the computer of the console and add the new device first:", command: passkeyLinkCommand },
    { title: "Where are my chats and my code kept?", text: "On your own computer. The console reads your chats from the files on that computer. The messages you write go to the AI service you choose." },
    { title: "Do I pay for the AI separately?", text: "The console uses your own account at Claude or Codex, with the price and limits of that account. Local Ollama models run on your own computer." },
    { title: "How is the console updated?", text: "A new version comes by itself and is installed when the console is idle." },
  ],
});

export const consoleGuideText: Record<Lang, (facts: GuideFacts) => ConsoleGuideText> = { fa, en };
