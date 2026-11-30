# m88: a #part opens below the header

## Why
The owner (2026-11-30): "Get started (free)" scrolls the landing page down, but the plans stop under the sticky
header, so "Our products" and half of the title are hidden. Every `#part` link (the header link "Our products", an
address like `/#plans`) had the same fault: the part's top went to the top of the window, behind the header.

## What changes
- CLI-68: a part reached by a `#part` link or address shows below the header, not under it.
- Client: every element with an id on a public page has a `scroll-margin-top` a little taller than the header, so the
  smooth link, the address on page load and a focused form field all stop below the header.
- Browser test: the button and the address both leave the plans' label below the header.
- No new setting.
