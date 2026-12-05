# Console UI

The embedded `dalan console` uses Dalan's [UI foundations](UI.md). The agent serves all its CSS, JavaScript and fonts locally.

- `agent/Dalan.Agent/Console/web/console-tokens.css` extends the semantic colors, spacing and type from `ui/tokens.css` with console dimensions, radii and layer order. Reference tokens from console styles. Use logical properties and isolate paths and model IDs with `bdi` or `dir`.
- `console-controls.css` extends `ui/controls.css` for the console. Use `button(props, ...children)` or `iconButton()` from `ui.js`. Static buttons use `class="button"` and the same variants. Use `primary` for the main action, `danger` for destructive actions and a label for icon buttons. For navigation to a different document use a link with the Button style.
- Use `card(title, ...content)` for a related group. A `.status-pill` includes visible status text. Set popover visibility and its trigger's expanded state with `setPopover()`. Use `.selection-row` with `aria-pressed` for buttons or `aria-checked` for radio choices. Keep icon and text centered within a control and restore focus to the trigger when a panel closes with Escape.
- Open `/#gallery` on the console to review synthetic examples. Check Persian RTL and English LTR, light and dark themes, keyboard focus, 320px portrait and 740×360 landscape. The CON-66 tests check first-party styles and Button usage. Compare Chromium evidence before merging.

In an active chat, keep the title and project beside New session, with the status and account controls together. The app header keeps the same Settings button on every view. Session details sit beside the session title. Keep session panels in the page flow beneath the header. Composer icons use the composer row size and align with the message field.

Keep full label line boxes so letters with descenders render in both writing directions. The Claude account picker uses the Settings quota meters for both windows, with a label for missing usage or reset data.

Account and Claude model use the same Button sizing in the session row. Open one panel at a time below the header and show the current choice in its button.
