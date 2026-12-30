# Design: a bot's own icons on its buttons

The contract is sections 3 to 6. `test-plan.md` says how each rule is proved.

## 1. What exists today

| Part | Today | Used here |
|---|---|---|
| Bot icon (REL-51) | One picture of the bot (PNG, JPEG, WebP; no SVG) in `relay.bots` | Same style of calls. Another thing: this change says "button icon" everywhere |
| Builder calls | `BuilderBots.MayChangeAsync`: owner, or an admin with the second factor; else 404 | The owner check |
| Inline button | Object with `text`, `style` and one action, in `jsonb` | Two more fields |
| Reply keyboard | Rows of plain texts, and `styles` beside them in `reply_keyboard_options` | Two more lists beside `styles`, so the rows stay texts |
| `Pictures` | Type and size from a PNG's first bytes; no image package | The PNG check |
| Service worker | Network first for files; never touches `/api/` | One new cache-first path |
| Messages in the browser | Only in memory; none stored | Section 6, offline |
| Status poll | An open chat asks `/status` every 30 s | Carries the icons' version |
| Bot SDK | None. Bots use HTTP or a Telegram library | Section 10 |

## 2. Decisions

1. **The message stores the name, not the picture.** The client finds the picture when it draws. Replace works everywhere at once,
   remove really removes, and no old pictures pile up. The other way (a fixed picture in each message) was refused: a removed picture
   would have to live as long as any message.
2. **An unknown icon is not an error.** The message is saved and the button shows its text. A 400 would stop a working bot the moment
   its builder removes an icon in the panel. A name of a wrong shape (`GitHub`, `a b`) is always a mistake, so it is a 400.
3. **`text` stays required**, also with `icon_only`. So one field gives the accessible name, the sent text and the fallback.
4. **Only a PNG goes out.** No SVG from a user is ever served, by any address. The uploaded file is not kept.
5. **The converter is `rsvg-convert`** (librsvg, Ubuntu package `librsvg2-bin`, updated with the system), started by systemd for one
   file at a time. Refused: an SVG package inside the server (a bug in it would run beside the database password and the tokens),
   ImageMagick (much bigger surface), and cleaning alone with SVG served to users.
6. **PNG takes the same road**: the server puts its bytes in an SVG of its own as `data:`. One converter, one result, no metadata.
7. **Two looks: `tint` true** (the button's text colour, through a CSS mask) **or false** (own colours). `tint` is the start value,
   because a black logo in its own colours disappears in the dark theme and the builder may never see it. No second file for dark:
   it can be added later as one more column.
8. **No new live event.** A change reaches an open chat with the next status answer, at most `Relay:ClientStatusRefreshSeconds` later.
9. **No warning in the send answer** for an unknown name. The button shows its text at once, and the panel gives the JSON to copy.

## 3. Contract for bots

### Core Bot API (`POST /v1/messages`, `PATCH /v1/messages/{user}/{id}`)
```json
{"user_id": 5, "text": "Menu",
 "inline_keyboard": [[{"text": "Pull Requests", "icon": "github", "callback_data": "prs"},
                      {"text": "Refresh", "icon": "refresh", "icon_only": true, "callback_data": "r"}]]}
```
```json
{"user_id": 5, "text": "Menu", "reply_keyboard": [[{"text": "Pull Requests", "icon": "github", "icon_only": true}, "Help"]]}
```

| Field | Value | Wrong |
|---|---|---|
| `text` | as today, 1 to 64 characters | 400 `bad_keyboard` |
| `icon` | `^[a-z0-9][a-z0-9_-]{0,31}$`; missing or null: none | another shape: 400 `bad_keyboard`; not a text: 400 `bad_request` |
| `icon_only` | true or false (start false) | true with no `icon`: 400 `bad_keyboard`; not a boolean: 400 `bad_request` |

The answer, the history and the stream give them back the way `style` does. An inline button carries `icon` and `icon_only` itself.
A reply keyboard keeps its rows of texts, and the options get two lists in the shape of the rows:
```json
"reply_keyboard": [["Pull Requests", "Help"]],
"reply_keyboard_options": {"persistent": false, "resize": false, "one_time": false,
                           "icons": [["github", null]], "icon_only": [[true, false]]}
```
Each is left out when no button uses it (`icon_only` when none is true). An edit that changes only an icon is a change, not "not modified".

### Telegram door
The same `icon` and `icon_only` on a button of `keyboard` or `inline_keyboard`. They are Dalan's own fields, like `table` in an entity:
Telegram ignores them, so one bot program works on both. A returned `Message` and `callback_query.message` carry them on inline buttons.
`icon_custom_emoji_id` stays ignored: it is the id of a Telegram emoji, not a name.

### What a press does
Nothing new. A reply button sends `text`; an inline button does its `callback_data`, `url` or `switch_query`. The bot is never told whether
the user saw the icon or the text.

## 4. Contract for the builder

Under `/api/builder/bots/{id}/button-icons`, with a session or an access key, for the owner or an admin (REL-37's check).

| Call | Does | Answer |
|---|---|---|
| `GET` | the list, by name | 200, below |
| `PUT /{name}?tint=true` | adds; the file is the raw body | 201 with the icon |
| `PUT /{name}?replace=true` | a new picture for an existing name; `tint` stays unless given | 200 with the icon |
| `PATCH /{name}` `{"name": "gh", "tint": false}` | renames, changes the look, or both | 200 with the icon |
| `DELETE /{name}` | removes | 200 `{"deleted": true}` |

```json
{"version": 7, "max": 50, "max_kb": 50,
 "icons": [{"name": "github", "tint": true, "url": "/button-icons/12/Vq3kT0x9f2LmA7cYwE8sRg.png", "updated_at": "2026-12-30T08:00:00+00:00"}]}
```

| Case | Answer |
|---|---|
| Not the owner, or no such bot | 404 `bot_not_found` |
| Bad name | 400 `bad_icon_name` |
| File over `Relay:MaxButtonIconKb` | 400 `icon_too_big`, without reading the rest |
| Not an SVG or PNG by its content, broken, no size, or a PNG over `Relay:ButtonIconMaxSide` | 400 `bad_icon` |
| An SVG with something not allowed | 400 `unsafe_icon`; the message names the part |
| The converter gave no picture or ran out of time | 400 `icon_not_drawn` |
| Name in use (add without `replace`, or rename) | 409 `icon_name_taken` |
| Already `Relay:MaxButtonIcons` | 409 `icon_limit` |
| Replace, change or remove of a missing name | 404 `icon_not_found` |
| Too many uploads in an hour | 429 `rate_limited` |
| Converter not there, or busy for too long | 503 `icon_converter_unavailable`; logged with no file content |

A refused call changes nothing: the old picture, name and version stay. Audit: `bot.button_icon` with `set`, `replaced`, `renamed`, `look` or
`removed` and the name.

## 5. Contract for the chat

- `GET /api/bots/{id}/button-icons` (session, the rules of the chat: private bot, passkey lock): `{"version", "icons": [{"name", "tint", "url"}]}`.
  A suspended bot answers version 0 and no icons.
- `button_icons_version` in `GET /api/bots/{id}/status`: the same number; 0 for a suspended bot or one that never had an icon.
- `GET /button-icons/{bot id}/{key}.png`: no session, like the bot icon. `key` is 128 random bits, new for each picture, so nobody can guess
  the icons of a private bot and an address never changes its content. Headers: `Content-Type: image/png`,
  `Cache-Control: private, max-age=31536000, immutable`, `Content-Security-Policy: default-src 'none'; sandbox`, and SEC-04's `nosniff`.
  Another key, a removed or replaced picture, a deleted or suspended bot: 404 with `no-store`.
  `private` keeps it out of shared caches, so a suspension works at once for everyone who does not have it.
  Outside `/api/`, because the service worker never touches `/api/`. It writes no access log row (no known caller).

### Lifecycle

| What the builder does | Open chat | Old messages | Saved picture |
|---|---|---|---|
| Adds an icon a button already names | icon shows after the next status answer | same | loaded once |
| Replaces | new picture after the next status answer | new picture | new address; the old one is dropped |
| Renames | buttons with the old name show their text | same | same address |
| Removes | text shows | text shows | dropped |
| Deletes the bot | the chat is gone | not shown | rows removed with the delete |
| Is suspended by an admin | text shows | text shows | not used, because the list is empty |

A bot that wants the old look after a rename edits or sends its message again. Bot token rotation and a change of username change nothing.
An account merge moves the bot, and the icons stay with the bot id.

## 6. Cache and offline

1. The chat holds the list of each opened bot in memory, with its version. It asks for the list when a chat opens and when the status names
   another version.
2. It loads only pictures that a loaded message uses, the hidden reply keyboard too, at most 4 at a time (50 at once would eat half of the
   100 calls a second of `Dalan:IpRequestLimit`). After a 429 it waits `Retry-After` and tries once more.
3. The service worker answers `/button-icons/` from its own cache `dalan-button-icons` first, then the network, and saves only a 200. This
   check comes before its `navigator.onLine` test. `/api/` stays never cached.
4. When a list arrives, the page drops that bot's saved pictures that are not in it. A logout, or a session that ended, drops the whole cache.
5. Offline: every icon that was loaded shows, also after switching between open chats. One that was not loaded shows its text. After a reload
   with no network there is no button to draw, because Dalan stores no message in the browser (CLI-221 opens the chat only for a draft).
   If messages are stored one day, the list must be stored with them.
6. A browser with no service worker uses its own HTTP cache with the same headers.

## 7. The upload

```
body (at most 50 KB) → who and name → hourly limit → room left? → check and rewrite → converter → check the PNG → lock, count, save
```

### 7.1 Check and rewrite (in the server, pure code)
- **PNG** by its first bytes; both sides 1 to `Relay:ButtonIconMaxSide` from the header, before anything is decoded.
- **SVG**: `XmlReader` with `DtdProcessing.Ignore` (many tools write a DOCTYPE; entities in it stay unknown, and using one is an error),
  `XmlResolver = null`, a character limit, at most 32 levels. The root is `svg` in the SVG namespace. Compressed `.svgz` is refused.
- The server **writes a new SVG** from an allow list. The converter never sees the user's bytes as they were.

| Kept | Dropped quietly | Refused with `unsafe_icon` |
|---|---|---|
| `svg g path rect circle ellipse line polyline polygon defs symbol use clipPath mask linearGradient radialGradient stop style` and their drawing attributes | comments, processing instructions, `title desc metadata`, elements and attributes of other namespaces (Inkscape and the like) | `script foreignObject image text filter pattern marker a`, animation, `on…` attributes, any other element of SVG, any address that is not `#id`, and in CSS every `@` rule, `\`, and `url(` that is not `url(#id)` |

- `text` is refused because a server has no fonts, so it would look different. The message says to turn text into shapes.
- An attribute that is on neither list is dropped; an address (`href`, `xlink:href`, `url(…)`) is never dropped quietly.
- The new root has `width`, `height` = `Relay:ButtonIconPixels`, the `viewBox` of the file (or its number `width` and `height`; none of them:
  `bad_icon`) and `preserveAspectRatio="xMidYMid meet"`: any shape fits the square, in the middle, on a clear ground.
  The same size is also written last in the root's `style` as `!important`, because CSS of the file (`style="width:24px"`) wins over the attributes.

### 7.2 The converter
`Relay:IconConverterSocket` (start `/run/dalan-icon/convert.sock`) is a Unix socket. Dalan writes the clean SVG, closes its writing side, and reads
the PNG. systemd starts one process for each connection:

```ini
# dalan-icon.socket
[Socket]
ListenStream=/run/dalan-icon/convert.sock
SocketGroup=dalan
SocketMode=0660
Accept=yes
MaxConnections=4
[Install]
WantedBy=sockets.target

# dalan-icon@.service
[Unit]
CollectMode=inactive-or-failed
[Service]
Type=exec
ExecStart=/usr/bin/rsvg-convert --format=png
StandardInput=socket
StandardOutput=socket
StandardError=journal
DynamicUser=yes
PrivateNetwork=yes
RestrictAddressFamilies=AF_UNIX
PrivateDevices=yes
PrivateTmp=yes
ProtectSystem=strict
ProtectHome=yes
ProtectProc=invisible
InaccessiblePaths=-/etc/dalan -/var/lib/dalan -/var/backups/dalan -/opt/dalan
NoNewPrivileges=yes
CapabilityBoundingSet=
SystemCallArchitectures=native
SystemCallFilter=@system-service
SystemCallFilter=~@privileged
MemoryDenyWriteExecute=yes
RestrictNamespaces=yes
LimitCPU=4
LimitCORE=0
RuntimeMaxSec=5
MemoryMax=256M
MemorySwapMax=0
TasksMax=16
OOMScoreAdjust=900
```

- The command has no argument from a user. `--unlimited` is never used: it turns off the parser's guards.
- No file, no network, no Dalan secret and no other user's file can be reached, also when librsvg itself has a bug.
- librsvg says it ignores scripts, events and animation, reads outside files only beside a base file (there is none for stdin), and has **no** limit
  of time or memory of its own. So those limits are here. That stdin gives no base file is not written in its manual: a test proves it.
- In Dalan: at most `Relay:ButtonIconConversions` at once, a wait of `Relay:ButtonIconConvertSeconds` for a place and the same for an answer, and it
  reads at most `pixels² × 4 + 64 KB`.
- The answer must be a PNG of exactly `Relay:ButtonIconPixels` on both sides; anything else is `icon_not_drawn`.

`rsvg-convert` is LGPL and runs as its own program, so Dalan's licence does not change. Before the release, check that Ubuntu's update of
`librsvg2-bin` has the open security fixes (one from 2026 is listed upstream for 2.61.5; the package was at 2.61.3 with Ubuntu's own patches).

### 7.3 Save
Table `relay.button_icons`:

| Column | Type | |
|---|---|---|
| `bot_id`, `name` | bigint, text | primary key; `bot_id` points to `relay.bots` |
| `key` | text | unique; 22 characters |
| `tint` | boolean | |
| `image` | bytea | the PNG; never read for a list |
| `updated_at` | timestamptz | |

`relay.bots.button_icons_version` integer, start 0. Each change is one transaction that first locks the bot's row
(`SELECT … FOR UPDATE`), then counts, writes and adds 1 to the version. The room is also looked at before the conversion, only to refuse early.

| Same time | Result |
|---|---|
| Two new names at 49 of 50 | one 201, one 409 `icon_limit` |
| The same new name twice | one 201, one 409 `icon_name_taken` |
| Replace and remove | in the order of the lock; a replace after the remove gets 404 `icon_not_found` |
| Two replaces | the later one stays; both addresses are new, the first is 404 |
| Bot deleted during a conversion | 404 `bot_not_found`, nothing saved |
| Admin lowers the limit under the count | all stay and may be replaced, renamed and removed; a new one is refused |

Room on disk: 50 icons of 128 × 128 are at most about 3.3 MB for a bot (noise) and usually under 200 KB. They are in the daily database dump.

## 8. New settings (`Relay:`)

| Key | Start | Range | |
|---|---|---|---|
| `MaxButtonIcons` | 50 | 1 to 500 | Owner |
| `MaxButtonIconKb` | 50 | 1 to 500 | Owner |
| `ButtonIconMaxSide` | 1024 pixels | 64 to 4096 | PNG upload |
| `ButtonIconPixels` | 128 pixels | 64 to 256 | drawn size; 24px on a 3× screen needs 72. New uploads only |
| `ButtonIconUploadsPerHour` | 200 | 10 to 5000 | per user; four full sets |
| `ButtonIconConversions` | 2 | 1 to 4 | at once, on the whole server; the socket takes 4 |
| `ButtonIconConvertSeconds` | 8 | 2 to 30 | the unit itself stops at 5 |
| `IconConverterSocket` | `/run/dalan-icon/convert.sock` | | hidden from the panel (ADM-06), like `Relay:FileFolder`. Empty: 503 |

## 9. Screens

### A chat button (`docs/UI.md`: tokens, inline start, no new button kind)
- Icon 20px before the text with the 8px gap; alone 24px. A new token pair `--button-icon` and `--button-icon-alone` in `ui/tokens.css`.
- It sits at the start side of the button's own direction and is never mirrored. Icon and text share one centre line. The button's
  height, equal widths, colours, ↗ mark and skeleton (CLI-53) do not change.
- `tint` true: a `span` with the picture as `mask` and `background: currentColor`; in forced colours `ButtonText`. False: an `img`.
  The mask is set through `element.style`: the CSP (SEC-04) refuses a `style` attribute, `blob:` and `data:`.
- A failed mask would leave an empty button, so the picture is loaded with an `Image` first. Until it is there, and after a failure, the text
  shows. A loaded address is remembered, so a redraw does not blink.
- With text the icon is hidden from screen readers. Alone, the button has `aria-label` and `title` with the text.

### The bot's page: a card "Button icons" after the bot's head card
```
 Button icons                                   3 of 50   [ + New icon ]
 Put an icon on a button by its name. A name that is not here shows the button's text.
 ---------------------------------------------------------------------
 [light ◐][dark ◐]  github     Follows the text colour   [Copy] [Edit] [Delete]
 [light ◐][dark ◐]  logo       Own colours               [Copy] [Edit] [Delete]
```
- One `.card`, `.rows`, `button.small`; the main action `newButton`. With none: the small `.empty`. At the limit the button is off and a note says why.
- Each row shows the icon on a light and on a dark button at the same time, whatever the page's theme is. That is the check the builder needs.
- **New icon** and **Edit** open one form in the card: file (`.svg`, `.png`), name (filled from the file's name, made valid), and two `.radio-card`s for the look.
  In Edit the file is optional. A changed name says first that buttons with the old name will show their text.
- **Copy** gives `{"text": "github", "icon": "github"}`. **Delete** asks first. Each action ends in a toast.
- Phone: the actions go under the name; nothing scrolls sideways at 320px.

| Key | فارسی | English |
|---|---|---|
| `buttonIcons` | آیکون‌های دکمه | Button icons |
| `buttonIconsNote` | با نام آیکون، آن را روی دکمه بگذارید. اگر نام اینجا نباشد، متن دکمه دیده می‌شود. | Put an icon on a button by its name. A name that is not here shows the button's text. |
| `buttonIconNew` | آیکون جدید | New icon |
| `buttonIconFile` | فایل SVG یا PNG، حداکثر {n} کیلوبایت | SVG or PNG file, at most {n} KB |
| `buttonIconName` | نام (حروف کوچک انگلیسی، عدد، خط تیره) | Name (a-z, 0-9, dash, underscore) |
| `buttonIconTint` | هم‌رنگ متن دکمه | Follows the text colour |
| `buttonIconOwn` | رنگ خود آیکون | Own colours |
| `buttonIconRename` | دکمه‌هایی که نام قبلی را دارند، فقط متن نشان می‌دهند. ادامه می‌دهید؟ | Buttons with the old name will show only their text. Go on? |
| `buttonIconDelete` | آیکون {name} حذف شود؟ دکمه‌هایی که آن را دارند، متن نشان می‌دهند. | Delete the icon {name}? Buttons that use it will show their text. |
| `buttonIconUnsafe` | این SVG بخشی دارد که مجاز نیست: اسکریپت، متن، عکس، فیلتر یا نشانی بیرونی. متن‌ها را به شکل تبدیل کنید و دوباره خروجی بگیرید. | This SVG has a part that is not allowed: a script, text, picture, filter or outside address. Turn text into shapes and export it again. |
| `buttonIconFull` | به سقف {n} آیکون رسیده‌اید. | You have reached the limit of {n} icons. |
| `buttonIconLater` | تبدیل آیکون الان در دسترس نیست. کمی بعد دوباره امتحان کنید. | Icons cannot be converted right now. Try again in a while. |

## 10. Compatibility and other repositories

| Pair | Result |
|---|---|
| Old bot, new server | Same JSON in and out: every new field is left out when unused |
| Old message rows | No data migration; missing fields read as none and false |
| Old open tab | Shows the text; the press works |
| New client, server rolled back | No list (404): texts |
| Server rolled back with new rows | It skips the unknown fields. If it edits such a message, the icon is lost, the text stays |
| New binary before the new units | Everything works but the upload, which answers 503 |

| Repository | What it does today | Needed |
|---|---|---|
| ArcaneBot | Python, sends button objects as plain JSON to Dalan's Telegram door, with `style` and emoji inside `text`; reads the pressed text and `reply_markup` back | Nothing to keep working. To use icons: upload them, add `icon`, and keep accepting the old texts with emoji, because old keyboards still send them |
| `console` | Its own page, not a chat bot | Nothing |
| Levelwise | Uses only "Login with Dalan" | Nothing |
| A bot with a typed library (for example `Telegram.Bot` for .NET) | The button class has no `icon` | The bot needs its own JSON or a subclass, or the core Bot API. Libraries that take plain objects or extra fields need nothing |

## 11. Where the code goes
- Contracts: `InlineButton` gets `Icon` and `IconOnly`; `KeyboardOptions` gets `Icons` and `IconOnly` in the shape of `Styles`. `IBotGateway` does not change.
- The fields are copied by hand in many places; one missed place loses icons on an edit, a clear or a merge: `InlineKeyboard.Of`/`ToRows`,
  `ReplyKeyboard.Of`/`ToOptions`/`Copy` (also the "null when nothing is set" test), `ChatService.IsValid`, `InlineButtonJson`,
  `ReplyKeyboardOptionsJson`, `BotApiEndpoints.TryReplyKeyboard`, `ReplyMarkup` and `InlineMarkupJson` of the adapter.
- New folder `src/Relay/Dalan.Relay/ButtonIcons/`: `ButtonIcon` (row), `IconFile` (check and rewrite, no I/O), `IconConverter` (socket), `ButtonIcons` (rules and
  transaction), `ButtonIconEndpoints`. The rules answer a `BuilderAnswer`, as `BuilderBots` does. A bot's delete (REL-49) removes the rows.
- Client: `buttonIcons.ts` (list, loading, cache; pure where it can be), a `buttonFace()` used by both keyboards, the card in `builder.ts`, `sw.js`, `i18n.ts`.
- `deploy/`: the two units, `librsvg2-bin` in `setup.sh`, both names and `.socket` in `units.sh` and `pull-deploy.sh`. `server-setup` runs by itself after the merge.
