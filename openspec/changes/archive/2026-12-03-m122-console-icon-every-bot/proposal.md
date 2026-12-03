# m122: the console icon for every bot of a PC with a console

## Why
The owner has bots on a PC that has the console, and sees no console icon in their chats. REL-67 gave `console_url`
only for a private bot, and CLI-153 drew a plain terminal glyph. The owner wants the icon on all bots of that PC, and the
same icon as the Console app.

## What changes
- REL-67: `console_url` for the builder of any bot (public or private) linked to the builder's site (REL-65). Others: no field.
- CLI-153: the header icon is the Console app's own icon (dark tile, prompt, green dot), right before the bell on a phone and
  a computer, in both directions and both themes.
- No new setting, no data change.
