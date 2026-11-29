# m67: Pages fit the edges of an iPhone in the installed app

## Why
The owner (2026-11-29) opened a bot chat as an installed app on an iPhone 16: the top of the header looked dim and
blurred, and there was extra empty space at the bottom. The blur is drawn by iOS (26 and later) under the status bar
of a Home Screen web app; a page cannot turn it off (WebKit bug 301994). The empty bottom was the page's own:
12px plus the home bar inset. The bars also had a green theme colour that matched no page.

## What changes
- CLI-128 (new): every screen keeps its content out of the status bar, notch and home bar with the safe-area insets,
  in a browser and in the installed app, on iOS and Android. The bottom is the larger of 12px and the home bar, not
  their sum. In the installed app on iOS the top gets 16px more, so the header is clear of the iOS blur.
- The browser and system bars (`theme-color`, the app manifests, `apple-mobile-web-app-status-bar-style` `default`)
  take the page background of the current theme, so the bar and the page are one colour.
- No new settings.
