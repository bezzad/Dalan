# m68: an icon editor for the bot icon

## Why
The owner (2026-11-29): a picked bot icon is cut to the middle square and shown round, so a picture that fills its square
(a robot with a transparent ground) loses its edges in the circle. The builder needs to see the circle and fit the picture
in it, like Telegram's "Set Photo".

## What changes
- CLI-50: after a picture is picked, an editor opens over the page: the picture under a round frame (a checkerboard where it
  is transparent), moved with a drag, zoomed with a slider, − and + buttons, two fingers or the mouse wheel. It starts on the
  middle square (as before). Zoom goes from the picture's long side at half the frame (zooming out leaves a transparent
  edge) to 4 times. "Set icon" uploads the frame as 512 by 512 with the same encoding rules (transparent: PNG, else WebP;
  opaque: JPEG on white). Cancel or Esc keeps the old icon. It works on a phone and in a right-to-left page.
- The bot icon is the only picture a user uploads as an icon or avatar today, so only its picker changes.
- No new setting: the zoom range is a drawing detail of the editor, not a limit of the service.
