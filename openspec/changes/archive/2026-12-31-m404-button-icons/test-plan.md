# Test plan

Every scenario of `specs/` is at least one test with its rule ID (`docs/TESTING.md`), written first and seen to fail. This file says where each goes
and lists what the scenarios do not spell out. All of it runs on GitHub, never on the owner's computer. No test calls a foreign host or the live site.

## 1. Where

| Rules | Place | Kind |
|---|---|---|
| REL-77, REL-78, REL-80, REL-81, REL-33 | `tests/Dalan.Relay.Tests/ButtonIconTests.cs` | Integration, real PostgreSQL |
| REL-79, REL-17, REL-20 | `tests/Dalan.Relay.Tests/ButtonIconKeyboardTests.cs`, beside `KeyboardStyleTests` | Integration |
| SEC-17 | `IconFileTests.cs` (the check alone) and `ButtonIconTests.cs` (through the API) | Unit, integration |
| SEC-18 | `tests/deploy/icon_unit_test.sh` | Shell: the unit's text everywhere; the real units only with `CI=true` |
| SEC-19 | `IconConverterTests.cs` | Integration with a fake socket |
| TG-31, TG-08, TG-14 | `tests/Dalan.Telegram.Tests` (examples in `Examples/`, and the real `Telegram.Bot`) | Contract |
| OPS-30, OPS-27 | `tests/deploy/setup_test.sh`, the test of `units.sh`, `Dalan.Admin.Tests` | Shell, integration |
| CLI-227 to CLI-231 | `client/tests/buttonIcons.test.ts`, `client/tests/sw.test.ts` | Node, pure logic |
| CLI-227 to CLI-231 | `tests/client-e2e/buttonIcons.spec.ts`, and lines in `alignment.spec.ts` | Chromium; look and direction also in WebKit |

## 2. The converter in tests
- **Real**: a small listener in `tests/Shared` opens a Unix socket in a temporary folder and starts the command of `ExecStart`, read from
  `dalan-icon@.service`, for each connection. So the tests and the server never use two commands. The CI job of these tests installs `librsvg2-bin`;
  a missing program fails the test by name, it does not skip.
- **Fake**: the same listener with a script: nothing, a text, a wrong size, a PNG that never ends, no answer, a slow answer. It counts how many run at once.
- Time comes from `TimeProvider`, except the two cases of the real unit (hang, memory).

## 3. Files for SEC-17 (small, made for the tests, in `tests/Dalan.Relay.Tests/Icons/`)

| Group | Files | Expected |
|---|---|---|
| Good | 24 × 24 one colour path; two colours; gradient with `<use>`; `<style>` classes; wide and tall `viewBox`; only `width` and `height`; UTF-16; a BOM; plain DOCTYPE | 201; right corners clear, right pixels drawn |
| Tools | exports of Inkscape, Illustrator, Figma, with their metadata | 201 |
| PNG | grey, palette, 16 bit, with alpha, 1 × 1, not square, animated | 201 |
| Active | `script`, `onload`, `onclick` in another letter case or with a prefix, `foreignObject`, `iframe`, `a href="javascript:"`, `animate`, `set` | 400 `unsafe_icon` |
| Outside | `image`, `feImage`, `use` of a file, `@import`, `url(http…)`, `url( 'file:…' )`, CSS with `\75 rl(`, `xml:base`, `<?xml-stylesheet?>`, XInclude | 400 `unsafe_icon`; the last three are dropped: 201, and nothing is opened |
| Entities | billion laughs, file entity, parameter entity | 400 `bad_icon` fast |
| Heavy | nested `use` (2^30 copies), 32 and 33 levels, a path of 50 KB, a huge `viewBox`, `NaN` and `1e999` numbers | 201 or 400, never over the time limit, and the next upload works |
| Wrong | empty, spaces, HTML, JPEG, SVGZ, cut PNG, PNG with wrong sizes in its header, SVG in no namespace, two roots | 400 `bad_icon` |

After each refused file: no row, no version change, no audit line of success, and no part of the file in the log.

## 4. Extra cases
- **Compatibility**: the saved JSON examples of messages from before this change pass byte for byte, on both doors. A row written by the old code is read,
  edited, cleared and merged. JSON with the new fields is read by a model without them (rollback).
- **Same time**: every row of the table in `design.md` 7.3, each with two real connections.
- **Session**: an upload with no session is 401; with an access key it works; from another site it is refused (SEC-05).
- **CSP**: the chat with both looks gives no CSP message in the browser's console.
- **Settings**: every new key has a name, help and range in both languages, and a place in `client/src/settings/topics.ts`.
- **Look** (`ui-test` evidence): the bot's page and a chat with every style, icon and text and icon alone, in light English desktop and dark Persian phone.
- **Rules**: `scripts/check-rules.sh` finds every new ID once the plan-only line is removed.

## 5. After the release (read only)
Check the version, that `sw.js` names the new cache, and that an unknown `/button-icons/1/x.png` is 404. Add nothing to a real bot: a real upload is
the owner's own first icon.
