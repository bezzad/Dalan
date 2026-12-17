# Design

## Context

Relay supplies the path to Sites. The old `/bots/<username>` address makes the client replace the URL with a dashboard path and query before the bot page reads the fragment.

## Goals / Non-Goals

Keep the code until the bot page consumes it. Keep the existing WebAuthn, session, freshness, owner, bot, expiry and single-use checks intact. No new settings.

## Decisions

Use the dashboard path in Relay. This also works with a cached client. For an old bot address, preserve the query and a valid passkey fragment until the bot page reads it. Leave other redirects, chat URLs, storage and the recovery UI unchanged. Verify the path and saved state through the API and exercise the browser across two origins.

## Risks / Trade-offs

A check started before deployment in a browser still running the old client may need to be started again. Neither version saves a code to persistent storage.
