# Design: a bot sends its own SVG on a button

## 1. The idea
An icon is data of the message, like the button's text. The server keeps and passes it. The browser of the user makes it safe and draws it.
So there is nothing to register, and nothing at Dalan to manage.

What the code says today, and what it means here:

| Found in the code | Meaning |
|---|---|
| A name must match `[a-z0-9_-]`, else 400 (`ButtonIconName`), on both APIs | SVG text never passed before, so `<` at the start is free to use |
| The CSP is `default-src 'self'` with no `img-src` (`SecurityHeaders.cs`) | The browser refuses `data:` pictures. The CSP must change by one word (section 6.1) |
| Messages live only in the browser's memory | Offline needs nothing new |
| A push has only the text or the file name (`OutboxWorker.PushAsync`) | Push does not change |
| Nothing compresses answers, not Dalan and not Caddy | Section 5 |
| A page has up to 100 messages and no size limit | Section 5 |
| `jsonb` cannot hold a NUL character | Such an icon is a 400, not a 500 |
| `MessageContent` is mapped with EF Core to one `jsonb` column | A list `{Key, Svg}` in it; no new table or column |

## 2. Decisions
1. **`icon` is one field for both forms.** Starts with `<`: the SVG. Else: a key of `icons`. A developer never has to choose a mode.
2. **A key with no SVG shows the text** (REL-84). Old bots with names go on, and old messages need no migration. But a text over 64 characters that is no SVG
   is a 400: it is always a mistake (a `data:` address, base64), and an error is the fastest help. 64 is the format of a key, not a limit to tune; old names had 32.
3. **The server does not look inside the SVG** (only text, not empty, can be stored, size). Cleaning must be where the drawing is, because only there we
   know how it is read. A second cleaner on the server could differ from the browser's and give false safety.
4. **An isolated picture, not inline SVG.** In an `img` the browser itself runs no script and loads nothing. Classes and ids of two icons never meet.
   The cleaning is the first wall, the `img` the second.
5. **`data:`, not `blob:`.** See 6.1.
6. **No colour at all means the text's colour** (CLI-233). Simple Icons and old Material icons have no colour, so the browser fills them black, and black on
   the dark theme is not readable. An SVG with even one named colour is a logo and stays as drawn, black too: changing a logo is worse. The docs tell the
   developer to write `currentColor` for a black icon that should follow the theme.
7. **An edit brings its own SVGs** (REL-85). No look-up in the old message: the same call always means the same thing, like the buttons themselves.
8. **New setting names.** `Relay:MaxButtonIconKb` exists with another meaning and may have an admin's value, so it is not used again.

## 3. Contract

### 3.1 Core Bot API
An SVG on a button (shortened here; the real text is the whole file):
```json
{"user_id": 5, "text": "Menu",
 "inline_keyboard": [[{"text": "Refresh", "icon": "<svg xmlns=\"http://www.w3.org/2000/svg\" viewBox=\"0 0 24 24\" ...>...</svg>", "callback_data": "r"}]]}
```
Written once, used many times, in both keyboards:
```json
{"user_id": 5, "text": "Menu",
 "icons": {"r": "<svg ...>A</svg>", "github": "<svg ...>B</svg>"},
 "inline_keyboard": [[{"text": "Refresh", "icon": "r", "callback_data": "r"}, {"text": "Code", "icon": "github", "url": "https://example.com"}]],
 "reply_keyboard": [[{"text": "Refresh", "icon": "r", "icon_only": true}, "Help"]]}
```
The answer, the `message` of a press, the history and the stream (`result` fields as today, only the new parts shown):
```json
{"inline_keyboard": [[{"text": "Refresh", "callback_data": "r", "icon": "r"}, {"text": "Code", "url": "https://example.com", "icon": "github"}]],
 "reply_keyboard": [["Refresh", "Help"]],
 "reply_keyboard_options": {"persistent": false, "resize": false, "one_time": false, "icons": [["r", null]], "icon_only": [[true, false]]},
 "icons": {"r": "<svg ...>A</svg>", "github": "<svg ...>B</svg>"}}
```
`reply_keyboard_options.icons` has **keys in the shape of the rows**, as today. The new `icons` beside `text` has **key to SVG** for both keyboards.

An edit, `PATCH /v1/messages/5/12`; `icons` works the same:
```json
{"text": "Done", "icons": {"ok": "<svg ...>C</svg>"}, "inline_keyboard": [[{"text": "Close", "icon": "ok", "callback_data": "x"}]]}
```
In a form (a file send), `icons`, `inline_keyboard` and `reply_keyboard` are JSON strings, as the keyboards are today.

### 3.2 Telegram-compatible API
```json
{"chat_id": 5, "text": "Menu",
 "reply_markup": {"inline_keyboard": [[{"text": "Refresh", "icon": "r", "callback_data": "r"}]], "icons": {"r": "<svg ...>A</svg>"}}}
```
```json
{"chat_id": 5, "text": "Menu", "reply_markup": {"keyboard": [[{"text": "Refresh", "icon": "<svg ...>A</svg>", "icon_only": true}, "Help"]], "resize_keyboard": true}}
```
A returned `reply_markup` is `{"inline_keyboard": [...], "icons": {"r": "<svg ...>"}}`. The three edit methods take the same. A library with fixed classes drops
fields it does not know; then the bot sends its own JSON, as for `icon` today.

### 3.3 The final acceptance, as it goes into `/llms.txt`
Download `refresh-cw.svg` from lucide.dev into the project folder. Nothing else is needed.
```python
import json, os, pathlib, urllib.request

svg = pathlib.Path("refresh-cw.svg").read_text("utf-8")
body = {"user_id": int(os.environ["USER_ID"]), "text": "Menu",
        "inline_keyboard": [[{"text": "Refresh", "icon": svg, "callback_data": "r"}]]}
request = urllib.request.Request("https://api.dalanet.ir/v1/messages", json.dumps(body).encode(),
                                 {"Authorization": "Bearer " + os.environ["BOT_TOKEN"], "Content-Type": "application/json"})
print(urllib.request.urlopen(request).read().decode())
```
```bash
jq -n --rawfile svg refresh-cw.svg --argjson user "$USER_ID" \
  '{user_id: $user, text: "Menu", inline_keyboard: [[{text: "Refresh", icon: $svg, callback_data: "r"}]]}' |
curl -sS https://api.dalanet.ir/v1/messages -H "Authorization: Bearer $BOT_TOKEN" -H "Content-Type: application/json" --data-binary @-
```
Telegram-compatible, the same with `https://api.dalanet.ir/bot$BOT_TOKEN/sendMessage`, no `Authorization` header, and
`{chat_id: $user, text: "Menu", reply_markup: {inline_keyboard: [[{text: "Refresh", icon: $svg, callback_data: "r"}]]}}`.
Send it as a body, never in the address: an address has room for about 8 KB.

### 3.4 What is wrong, and what is not

| Given | Core API | Telegram-compatible (`description`) |
|---|---|---|
| `icon` or a value of `icons` is no text; `icons` is no object; `icon_only` is no boolean | 400 `bad_request`, names the field | 400, names the field |
| a used `icon` is empty, or has a NUL character or half a surrogate pair | 400 `bad_keyboard`, names the field | same |
| `icon_only` true with no `icon` | 400 `bad_keyboard` | same |
| no SVG and over 64 characters | 400 `bad_keyboard`: "`icon` takes the text of the SVG file (it starts with `<`) or a key of `icons`" | same |
| one used SVG over `MaxIconSvgKb` | 400 `icon_too_big` with `64 KB` | `icon is too big: at most 64 KB` |
| the used SVGs of the call over `MaxMessageIconsKb` | 400 `icons_too_big` with `256 KB` | `icons are too big: at most 256 KB in one message` |
| a key that is not in `icons`; an SVG that is broken or not safe; an entry nobody uses | 200 | 200 |

## 4. Server
- `MessageContent.Icons`: a list of `{Key, Svg}`, null when none. The name of a button stays in the fields of m404.
- One function makes the stored form from the two keyboards with their SVGs: trim (spaces and U+FEFF), resolve each button against `icons` of the call, check
  sizes, put equal texts together (ordinal compare, no hash), then give keys. A given key stays when it is free; an SVG with no key, or whose key another SVG
  has, gets the smallest free number. A name with no SVG also counts as taken, so a made key never gives it a picture.
- An edit takes the SVGs of the reply keyboard from the stored message and those of the inline buttons from the call, and runs the same function.
  The size check covers only what the call sends, so a lower limit never blocks a change of text.
- "Not modified" compares the SVGs behind the buttons, not the keys.
- Places that copy a message's content by hand and would lose the SVGs: `MessageContent.Copy`, `ReplyKeyboard.Copy` and `MakeStub` (a stub keeps the reply
  keyboard, so it keeps those SVGs only), the clear, `Message.ToBot`, `ChatMessageJson`, `SentMessageJson`, `InlineMarkupJson`, `TryReplyKeyboard`, `ReadForm`, `ReplyMarkup`.
- Contracts: `OutgoingMessage`, `MessageEdit` and `BotMessage` get `Icons`; `BotError` gets the two size errors. Keys of `icons` go out exactly as they came.
- Migration: no SQL. Only the model snapshot of EF Core changes, as the column is `jsonb`.
- Rollback: an older Dalan skips the unknown field. It shows the texts, and loses the SVGs of a message it edits.
- Parsing of a JSON text with half a surrogate pair throws in `GetString`; it must become a 400.

## 5. Size: what is enough and what is added
Counted with the start values (100 messages in a page, 200 kept in a chat, 30 calls a second for a bot). A Lucide file is about 0.5 KB.

| Part | Usual bot: 12 Lucide icons on each message | Worst: 256 KB on each message | Decision |
|---|---|---|---|
| Request body | 6 KB | Kestrel takes 28 MB. 100 buttons with one 64 KB SVG written out are 6.4 MB | Enough. `icons` makes it small. A field of a urlencoded form may have 4 MB; over that is a 400. ASP.NET has no such limit for a multipart field, only for the body |
| Rate limits | no change | 7.5 MB/s from one bot | Enough: a bot may send files of 20 MB at the same rate today |
| Page of history | 0.6 MB | 25 MB in one answer, twice that in memory | **Added**: REL-86, at most 2 MB a page |
| Answer on the wire | 0.6 MB for the same 12 pictures 100 times | 2 MB | **Added**: REL-87, compression of this one answer |
| Live stream | 6 KB an event | 100 waiting events are 25 MB for one slow reader, then LIVE-08 cuts it | Enough |
| Outbox | the row lives for a moment | 256 KB a row, 100 rows a round | Enough |
| Database | 1.2 MB a chat before PostgreSQL compresses it | 50 MB a chat after each hourly sweep, more between two | Enough, see "Not added". `HistoryMessages`, `HistoryDays` and the two size limits are the handles |
| Queue of a bot | a press carries the message | one waiting update per user (Q-04), and at most `MaxUpdatesPerPoll` (100) that the bot read and did not confirm: 25 MB in one answer, as in a history page before REL-86 | Enough: only an approved builder can do it, and only with its own bot; files move more today |
| Push | none | none | Nothing |

- **Page**: the sizes are asked from PostgreSQL first (`octet_length(content::text)` in the order of the page), then only the rows that fit are read, so a big
  page never gets into memory. An old open page does not know `more`; on a page that was cut it stops early until a reload. That needs over 2 MB in one page.
- **Compression** only for `GET /api/bots/{id}/messages`, using `CompressionLevel.Optimal`. At `Fastest`, the repeated menu in REL-87 took 31% with Brotli and 10.2% with gzip, above the 10% limit. Over HTTPS, compression can leak a secret that stands beside text of an attacker. This answer
  has no secret of Dalan (no token, key or session), and another site cannot ask for it with the user's session (SEC-05). Never turn it on for all answers.
- **Not added**: a limit of bytes for a bot in a day. Said openly: between two sweeps a bad bot could write up to 27 GB in an hour at the worst sizes, and with files it can fill the disk even faster today.
  Both need one common limit, so it is a change of its own. Until then an admin suspends the bot, and the two size limits work at once.

New settings (`Relay:`). The first two are in the topic "Button icons" of the admin settings, the third beside `MaxMessagesPerSync`:

| Key | Start | Range | Name in the panel (fa / en) |
|---|---|---|---|
| `MaxIconSvgKb` | 64 KB | 1 to 1024 | «حجم یک آیکن دکمه» / "Size of one button icon" |
| `MaxMessageIconsKb` | 256 KB | 1 to 4096 | «حجم آیکن‌های یک پیام» / "Icons of one message" |
| `MaxSyncPageKb` | 2048 KB | 256 to 16384 | «حجم یک صفحه از پیام‌ها» / "Size of one page of messages" |

Two numbers are fixed in the client: 10,000 drawn elements (SEC-21) and 8 MB of kept drawings (CLI-235). They are guards of the browser, not rules of the product: a real icon of 64 KB is far below 10,000
elements, and a drawing that left is only made again. The client has such numbers today (4 downloads at once, 3 toasts).

## 6. Client

### 6.1 The picture address and the CSP
`'self'` does not cover `data:`, so today's CSP refuses it. The CSP gets `img-src 'self' data:` and nothing else changes: scripts, styles, frames and connections stay `'self'`.

| | `data:` (chosen) | `blob:` |
|---|---|---|
| CSP | one word, pictures only | one word, pictures only |
| If the user opens it in a tab | a page with no origin: no session, no storage | a page **of our origin** |
| Life | a text; nothing to free | must be freed, and never while a button still uses it |

A `data:` picture sends nothing out, so the rule "nothing from another host" stays whole.

### 6.2 From text to picture
1. Cut everything before the root tag: byte order mark, prolog, comments, processing instructions, DOCTYPE. A DOCTYPE with `[` or any `<!ENTITY` outside a comment: refuse, before any parser sees it.
2. Parse with `DOMParser` as `image/svg+xml`. When `xmlns` or a used `xmlns:xlink` is missing on the root tag, add it first. `parsererror`, or a root that is not `svg`: refuse.
3. Remove what SEC-20 names. Also an animation that writes `href` or an `on…` attribute, and `xml:base`. Editor elements and attributes go too. An `image` or `feImage` stays only with
   `data:image/png`, `jpeg`, `gif` or `webp`.
4. CSS: each `<style>` is read by the browser (`CSSStyleSheet.replaceSync`) and written again with only style rules, `@media` and `@keyframes`; a declaration with an address that is not
   `url(#id)` is dropped. The same for `style` attributes. So escapes like `\75 rl(` cannot hide anything.
5. Count what would be drawn: each element, plus what its `#id` links bring, links in CSS too, each id counted once and kept. A circle or over 10,000: refuse.
6. Make the `viewBox` when it is missing. With neither, the browser's own 300 × 150 holds, as in a tab.
7. No named colour (section 2, 6): `fill="currentColor"` on the root when the root has no `fill`. A `mask` with no `fill` gets `#000`, because it would take over the root's new colour and cut other parts.
   Named means: a value of `fill`, `stroke`, `stop-color`, `flood-color`, `lighting-color` or `color` in an attribute, a `style` or a `<style>`, that is not `none`, `transparent`, `currentColor` or `inherit`;
   or an embedded picture. Masks and clips are left out.
8. Write the text with `XMLSerializer`, and leave one place on the root for `color`. A root with its own `color` keeps it.

Steps 1 to 8 run once for an SVG. For a button, the colour is filled in and the text becomes `data:image/svg+xml,…` in an `img` with `alt=""`.
It works on the button's computed `color`, so it runs after the button is in the page, in the same task: no blink. A picture that the browser cannot draw gives `error`, and the text shows.

- **Redraw** when `data-theme` changes, and when `forced-colors` or `prefers-reduced-motion` changes. Hover, focus and the waiting state do not change a button's text colour today; a test keeps that true.
- **Reduced motion**: the timed elements (`animate`, `animateTransform`, `animateMotion`, `set`) are left out and a last CSS rule stops animation and transition.
- **Kept by**: the SVG's text and the colour, in a `Map`. A hash was planned; a `Map` already finds a text, and the browser's hash is asynchronous, so the button would blink.
- **Look**: `.button-icon` (20px), `.alone` (24px), row widths and gaps of `docs/UI.md` stay. `.icon-mask` leaves in the removal step.
- **Old keys on old objects**: read `icons` with `Object.hasOwn`, because a bot may send the key `constructor`.

## 7. Steps, each safe alone

| Live | What a user sees |
|---|---|
| Only the server part | SVGs are kept. The old client shows texts for them; uploaded names still show |
| Only the client part | Nothing new comes; uploaded names still show |
| Both | The new way works. A name with no SVG still looks in the old list, so nobody loses a picture yet |
| Removal | Only the new way. A name shows its text |

The client asks the message's `icons` first, then the old list. The removal step deletes the second half.

## 8. Removal
- **Server**: folder `ButtonIcons/`, `ButtonIconName`, the builder calls, the list and picture addresses, `button_icons_version` in the status and in `Bot`.
- **Settings, eight**: `MaxButtonIcons`, `MaxButtonIconKb`, `ButtonIconMaxSide`, `ButtonIconPixels`, `ButtonIconUploadsPerHour`, `ButtonIconConversions`, `ButtonIconConvertSeconds` and the hidden
  `IconConverterSocket`. A value an admin saved is skipped at start with one warning, as today for an unknown key.
- **Client**: `ownerIcons.ts`, `iconPreview.ts`, `buttonIcons.ts`, their part of `api.ts`, `builder.ts`, `chat.ts`, `main.ts`, `design-system.ts`, `topics.ts` and `app.css`, and the special path in `sw.js`.
  Texts that leave the site, in both languages: every key `buttonIcon…` of `i18n.ts`, from `buttonIcons` to `buttonIconClear` (26). No text is added to a page.
- **Server machine** (OPS-31): `setup.sh` removes the two units and the package `librsvg2-bin`. The library `librsvg2-2` stays: another package may need it, and alone it does nothing.
  `server-setup` starts by itself because `deploy/` changed. It can run some minutes before the new Dalan is live; an upload in that time answers 503, as designed in m404.
- **Data**: the table `relay.button_icons` and the column `bots.button_icons_version` stay, unread. The migration changes only the model. The delete of a bot (REL-49) goes on deleting its rows.
  Dropping them is a later decision, and never while the table has rows. For a rollback they are still there.
- **Tests of removed rules**: `check-rules.sh` wants a test for each ID in `openspec/specs/` until the archive. So the tests that prove the removal (404, no card, no unit) carry the old IDs.

## 9. Risks

| Risk | Answer |
|---|---|
| A browser engine lets the page's CSP block `<style>` inside a `data:` picture | The first client test shows a `<style>` icon under the real CSP in Chromium and WebKit, before the rest is built. If one fails, stop and change this design |
| A new way around the cleaning | The `img` still runs and loads nothing; the test of the second wall skips the cleaning (SEC-20) |
| A logo with black in the dark theme | By design; the docs say how to follow the theme |
| A bot library drops `icons` | The text shows; the docs say to send plain JSON |
| ArcaneBot sends names | Its buttons show texts after the removal, until it sends its files. Said to the owner before the removal is merged |
