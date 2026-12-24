# Design

This file is the source of truth for every text about Dalan Console. A page may say only what the table below marks **Yes**, or
the working half of a **Part** row. Checked on main `c08d316d` (2026-12-24) in the code, the specs and the tests; tests are in
`tests/console/test_dalan_console.py` unless another file is named. Read the rule again before a claim: the console changes often.

## 1. What works today

| Capability | State | What really works | Limits (say nothing against them) | Evidence |
|---|---|---|---|---|
| AI orchestration | **Yes** | The main session of a project splits a request into tasks and hands each to a thread (its own Claude or Codex session). Tasks have a priority and "after" links. Threads report back. A person can stop, continue or cancel each one. Works with a Claude and with a Codex main session. | One main session per project. General chats never hand out threads (CON-181). | CON-122, CON-143 to CON-147, CON-152, CON-232, CON-311; `Threads.Schedule.cs`; `test_the_main_session_hands_tasks_to_threads`, `test_a_codex_main_session_hands_tasks_to_threads`, `test_the_parent_queues_tasks_by_priority_and_prerequisites` |
| Automatic model selection | **Part** | For **threads**: the router picks engine, model, effort and account by the kind of task and the free quota, and the thread shows why. | The model of a chat or of the main session is the person's own pick. Only near a usage limit may a chat move to another account or model (CON-418 to CON-420). Never write "always the best model". | CON-400 to CON-405, CON-410, CON-411, CON-413, CON-421; `Routing.cs`, `Capacity.cs`; `ThreadPolicyTests.cs`, `test_routed_specialists_and_their_join`, `test_the_main_session_keeps_the_owners_model_for_every_message` |
| Several providers, models and accounts | **Yes** | Many Claude accounts and many Codex (ChatGPT or API key) accounts side by side. Local models of Ollama. Account and model can change inside a chat. Models can be turned on and off. | The person brings their own subscription or key. Ollama and its models are installed by the person; a local model runs through Claude Code. | CON-32, CON-62 to CON-65, CON-74, CON-75, CON-90, CON-97, CON-120, CON-271, CON-290, CON-291, CON-294, CON-296, CON-303; `consoleV2Accounts.spec.ts`, `consoleModelNames.spec.ts` |
| Usage monitoring | **Yes** | The 5-hour and weekly limits of each Claude and Codex account, with the reset time. Token history by day, model, engine and app. | Local models have no limit to show. Token history has no price. | CON-69, CON-73, CON-131, CON-299, CON-300, CON-320, CON-332; `consolePaneUsage.spec.ts`, `consoleV2Pages.spec.ts` |
| Account switching | **Yes** | One press moves a chat to another account or engine and carries the conversation. | A move between engines carries a text of the chat, not the engine's inner state. | CON-95, CON-101, CON-291; `test_the_main_session_hears_of_a_thread_limit_and_the_card_switches_it` |
| Context summary | **Yes** | Compact, and "Summarize and clear", which keeps the same session with a summary. The context ring shows how full it is. | The ring is for Claude chats. Summarize needs an idle chat and is not for local models. | CON-99, CON-100, CON-163, CON-272 to CON-274, CON-315, CON-417; `test_summarize_and_clear_keeps_the_session_and_sends_the_waiting_message_after` |
| Task continuity | **Yes** | After a usage limit resets, stopped work goes on by itself. The task queue survives a restart of the console. A thread can move to another account that has room. | The computer must be on. When the reset time is unknown the task waits. | CON-146, CON-225 to CON-228, CON-410, CON-420; `test_the_main_session_resumes_its_own_interrupted_work` |
| Concurrent threads across projects | **Yes** | Threads of all projects run at the same time under one scheduler. A switch runs them one by one. | At most `thread_max` at once (3 at the start, can be changed) and only while an account has room. Do not promise a number. | CON-232, CON-404, CON-405, CON-408; `test_threads_off_runs_them_one_after_another_and_on_together` |
| Projects | **Yes** | A project has a name, icon, goal, instructions and one or more folders. Pin, archive, usage per project. | The console works only in the folders the person added. | CON-17, CON-72, CON-152, CON-154, CON-168, CON-190; `test_projects`, `test_project_settings` |
| Conversation history | **Yes** | Past chats of Claude Code and Codex on the computer, also ones made outside the console. Search, pin, archive. | Read from the computer's own files; Dalan's servers keep none. | CON-34, CON-136, CON-137, CON-156, CON-216; `test_history_turn_lines` |
| Context retention | **Yes** | A shared memory: rules for all projects or one project, given to every account and engine. | Limited size. The person approves each new rule. | CON-33, CON-34; `test_memory_for_every_account_and_engine` |
| General AI chat | **Yes** | A chat with no project, for any question, with photos and files. | Runs on the person's own Claude or Codex account. No threads. | CON-54, CON-181, CON-191, CON-381 to CON-387; `test_a_general_chat_runs_in_its_own_folder_and_never_leads_threads`, `consoleFiles.spec.ts` |
| Remote terminal | **Yes** | Real shell tabs of the computer in the browser, on a phone too (Linux, macOS, Windows). | Runs as the person's own user, never root. It is on from the start and can be turned off in Settings > General; opening it asks for a new passkey login, and it closes after 15 idle minutes. | CON-19, CON-71, CON-84, CON-169, CON-172, CON-298; `test_shell_tabs`, `test_shell_off_then_on`, `ConsoleSystemsTests.cs` |
| Direct computer management | **Part** | The terminal, and AI that works in the project folders and asks before a risky step. | There is no remote desktop, no file manager and no system panel. **Never advertise** "full control", "remote desktop" or "manage your computer". Say "terminal" and "AI works on your projects". | CON-19, CON-381 to CON-387 |
| Advanced settings | **Yes** | Models, reasoning effort, routing, accounts, memory, plugins, devices, theme, language, automatic update. | | CON-67, CON-78, CON-102, CON-103, CON-413; `consoleV2Settings.spec.ts` |
| Secure Connection («اتصال امن») | **Yes** | Settings > Network: Claude Code and Codex go through a connection the person chooses: the system proxy, their own connection link, or their own Linux server that the console prepares over SSH. It checks that Claude and Codex really answer. | The person brings the server or link; Dalan supplies none. Only Claude Code, Codex and the usage check use it; the terminal and the rest of the computer do not. Automatic setup of a server needs Debian or Ubuntu. | CON-338 to CON-341, CON-345 to CON-373, CON-424 to CON-440, CON-444; `ConsoleNetworkTests.cs`, `consoleNetwork.spec.ts`, `test_the_real_claude_and_codex_take_the_route` |
| Safe login | **Yes** | Only the owner's passkey opens the console. It is locked to its own computer. Accounts are kept sealed on that computer. | | SITE-29, SITE-30, SITE-54, SITE-60 to SITE-62, AGT-35, CON-04, CON-07; `passkey.spec.ts`, `device.spec.ts` |
| Voice to text | **Part** | The microphone writes what the person says. | Depends on the browser; no Persian on an iPhone. Not in the main texts. | CON-42 |

**Must not be advertised:** remote desktop or full control of the computer; automatic choice of the model for every chat; a free
AI account or a server for the connection from Dalan; a fixed number of threads; Persian dictation on every phone.

**Systems.** The agent and the console run on Linux, Raspberry Pi, macOS and Windows 10 (1809) or 11. The full black-box tests
run on Linux; Windows and macOS have unit tests and a start test (`ConsoleSystemsTests.cs`, CON-84, DEL-21).

## 2. The real way in (source of truth of the guide)

| # | Step | What the person does | What Dalan does by itself | Differs by system? |
|---|---|---|---|---|
| 1 | Account and login | Logs in to dalanet.ir with SMS, email or GitHub. A builder needs a verified mobile number (AUTH-39, CLI-66). | Makes the person a builder after the number is verified. | No |
| 2 | Address of the console | Picks a name in the guide, for example `console`. | Suggests a free name (CLI-164, SITE-53). `setup` reserves it: `https://<name>.dalans.ir`. No separate step on the site. | No |
| 3 | Install Dalan | Runs one line. | Finds the right file for the system, checks it and puts `dalan` on the path. | **Yes**: `curl … | sh` on Linux, Raspberry Pi and macOS; `irm … | iex` in PowerShell on Windows |
| 4 | Connect Dalan | Makes a key in the guide and runs `dalan login <key>`. | Keeps the key on the computer. | No |
| 5 | Start the console | In the folder of a project, as their own user (never root), runs `dalan console setup --name <name>`. | Reserves the name, turns passkey login on, adds this folder as the first project, installs the service that starts with the computer (AGT-14), locks the console to this computer (AGT-35), shows a one-time link and a QR (AGT-34). | Same command. Only the question of the system differs: the sudo password on Linux and macOS, an Administrator window on Windows |
| 6 | Passkey | Opens the link, on the computer or by the QR on the phone, and makes the passkey with a fingerprint, face or PIN. | The link works once. If a passkey exists already, the new computer shows six digits to approve on a device that has it (SITE-62). | **Yes, small**: Windows Hello needs a Windows PIN first |
| 7 | AI accounts | Settings > AI accounts > Add AI account: Claude (a token from `claude setup-token`) or Codex (ChatGPT sign-in with a code, or an API key). Ollama models appear by themselves. | Finds Claude Code and Codex, and installs them with their official installer on one press (CON-281 to CON-283). | **Yes**: one-press install on Linux and macOS; on Windows the console opens the official download page |
| 8 | Secure Connection (only if Claude or Codex does not open) | Settings > Network > New connection: the system proxy, a connection link, or an own server. | Installs the needed program, connects, and checks Claude and Codex. | No |
| 9 | On the phone | Opens the same address and logs in with the passkey. For a new device: Settings > Devices > Add a device, then scan the QR (5 minutes, once), or `dalan passkey link` on the computer (CLI-182). Then "Add to Home Screen". | | Only the browser's own menu name (Safari or Chrome) |
| 10 | First project and chat | Projects > New project (name, goal, folder), or uses the folder of step 5. Writes the first request. Or Chat > New chat for a general question. | Makes the main session of the project. | No |

So only steps 3, 6 and 7 really differ by system. The guide shows the system picker once, at step 3, and the later steps follow
it. Updates of the agent are automatic (CON-67); the guide has no update step.

## 3. Decisions

- **Navigation.** The header gets a fourth link: Our products, **Console**, Showcase, Guide. The console is the one product with
  a page of its own; bots and sites are explained by their card and guide, so they get no link. A "Products" drop-down was
  rejected: it hides three links behind one more press. The four short words must fit one row at 760px in both languages; below
  that they fold into ☰ as today. The footer's Product column lists the three products. The Console icon of the chat header
  (CLI-153) and My apps > Console (CLI-162) stay as they are: they are for a person who has one or wants to install it.
- **Address.** `/console`. The host lists its client pages by name (`src/Dalan.Host/ClientApp.cs`), so it is added there. The
  browser tests serve the agent's page under `/console/` (with the slash); `/console` without the slash is free.
- **Card goes to the page.** The console's product card opens `/console`, not the guide: a visitor must first see what it is.
  The page's main button opens `/guide/console`.
- **Showcase.** The page is "Built by our customers", so the console does not stand among them. It gets its own part after
  them, "From Dalan" («از خود دالان»).
- **Words.** «اتصال امن» / "Secure Connection". Never "VPN". Never what Dalan does not offer. English never names the country
  (CLI-41). Product names (Claude, Codex, Ollama) only as things the person connects, never as a partner of Dalan.
- **SEO.** The app is one HTML file, so a search engine sees one title for every page. The host already replaces parts of that
  file for a bot's page (REL-54); the same way it puts the title, description, address and picture of each public page. The HTML
  is Persian (the start language); the client sets the English title when the language is English. No page per language: an
  address stays one screen (CLI-51).
- **Pictures.** From the real console page with demo data, never drawn and never from a real console (CLI-198).

## 4. Pictures (built)

`client/public/console-shots/`: `shots.json` names each picture with its size and its alt text in both languages; the files are
`<name>-<en|fa>-<light|dark>.webp`. Use `width` and `height` from the list and `loading="lazy"`, and pick the file by the page's
language and theme. Phone pictures are 780 × 1688 (a 390 × 844 screen), desktop ones 1920 × 1200 (1280 × 800).

| Use | Pictures |
|---|---|
| Product page | `desktop-threads`, `sessions`, `chat`, `threads`, `threads-list`, `accounts`, `models`, `usage`, `projects`, `new-project`, `terminal`, `network`, `desktop-usage`, `desktop-terminal` |
| Home and showcase | `desktop-threads` with `threads` or `chat` |
| Guide | `passkey-register`, `passkey-login`, `add-account`, `ai-accounts`, `network`, `add-phone`, `new-project`, `chat`, `terminal` |

How to make them again: `docs/CONSOLE-UI.md`, "Product pictures".

## 5. Found on the way, not in this change

The console's own Network page still has the word "VPN" in one sentence (`netScope` in `agent/Dalan.Agent/Console/web/i18n.js`,
both languages) and in two problem texts. The pictures do not show it. Changing it needs an agent release, so it is a separate
small change if the owner wants it.

In Settings > AI accounts the tick of the default account is grey on violet and hard to see: `.acct-pick .icon` in the console's
`app.css` wins over the colour of `.acct-check`. Also an agent change.

On a phone in Persian the back arrow of a chat's header points the wrong way: the mirror rule in `app.css` (`:dir(rtl)
:is(#set-back, #btn-main, .set-row)`) leaves out `#btn-list`. The same small agent change can fix all three, then the pictures
are made again.
