## Context

Each composer made its own engine and closed it when the chat or tab left. No memory measurement asked for that: the close came with releasing the microphone.

## Decisions

- One `Speech` instance per page. A composer owns only its microphone, file job and session.
- Idle: a timer starts when the engine is ready and no session runs; each use starts it again. Default 600 seconds, set by `Relay:SpeechIdleSeconds`.
- A load that is still running goes on when the chat changes. Only the person's Cancel on a file job stops it, as before.
- Logout and an ended session close the worker. A page that goes away takes its worker with it.

## Risks

The model stays in memory for the idle time. A phone may still drop a background page; it then loads again from the files kept in the browser.
