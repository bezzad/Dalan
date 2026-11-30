# m79: the icon editor works under the app's CSP

## Why
The owner (2026-11-30): every picture picked for a bot icon gave "The icon must be a small PNG, JPEG or WebP image".
The editor of m68 showed the picture through a `blob:` address, and the app's CSP (SEC-04, `default-src 'self'`)
refuses it, so the picture never loaded. The browser tests ran without that CSP, so they did not see it.

## What changes
- CLI-50 (no rule change): the editor and the icon preview draw the picture on a canvas from `createImageBitmap`, with no
  `blob:` or `data:` address.
- The browser test page of the editor has the app's CSP, so this cannot come back unseen.
- No new setting.
