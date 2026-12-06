# Console UI

The embedded `dalan console` uses Dalan's [UI foundations](UI.md). The agent serves all its CSS, JavaScript and fonts locally.

- `agent/Dalan.Agent/Console/web/console-tokens.css` extends the semantic colors, spacing and type from `ui/tokens.css` with console dimensions, radii and layer order. Reference tokens from console styles. Use logical properties and isolate paths and model IDs with `bdi` or `dir`.
- `console-controls.css` extends `ui/controls.css` for the console. Use `button(props, ...children)` or `iconButton()` from `ui.js`. Static buttons use `class="button"` and the same variants. Use `primary` for the main action, `danger` for destructive actions and a label for icon buttons. For navigation to a different document use a link with the Button style.
- Use `card(title, ...content)` for a related group. A `.status-pill` includes visible status text. Set popover visibility and its trigger's expanded state with `setPopover()`. Use `.selection-row` with `aria-pressed` for buttons or `aria-checked` for radio choices. Keep icon and text centered within a control and restore focus to the trigger when a panel closes with Escape.
- Open `/#gallery` on the console to review synthetic examples. Check Persian RTL and English LTR, light and dark themes, keyboard focus, 320px portrait and 740×360 landscape. The CON-66 tests check first-party styles and Button usage. Compare Chromium evidence before merging.

In a chat the session bar is one row (CON-68): a state dot with no word (the state, Claude's version and the context in its tooltip), the session's account with its usage ring and `5-hour · weekly` percents like the app header (the percents hide under 30em), the title and project, then End (exit icon), Archive and New session as icon buttons with tooltips. There is no Session details panel. The app header keeps the same Settings button on every view. Keep the account panel in the page flow beneath the bar. Composer icons use the composer row size and align with the message field.

Keep full label line boxes so letters with descenders render in both writing directions. The Claude account picker uses the Settings quota meters for both windows, with a label for missing usage or reset data.
