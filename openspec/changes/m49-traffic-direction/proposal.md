# m49: the traffic pictures show the way the packets go

## Why
The owner (2026-11-28) sent a recording of ngrok's product cards: the dashed lines themselves move, so the eye sees
where the traffic goes. On Dalan's cards one dot slid down from the users and another slid up from the computer, and the
fork under Dalan stood still, so the way of the traffic was not clear.

## What changes
- CLI-107 (new): every line of a plan's picture is dashed and its dashes march the way a request goes: from the visitors
  (or users) down into Dalan, from the middle of the fork out to each branch, and down to the app on the computer.
  A small arrow at the end of each line points the same way. With reduced motion the lines stand still.
- The frame still says "outgoing only" for the bot plan: the computer opens the connection, the messages come down it.
- Only CSS and the picture's markup; no server change and no new setting.
