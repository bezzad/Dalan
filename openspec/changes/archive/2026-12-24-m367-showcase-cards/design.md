# Design

## Context

Site previews share a bilingual catalog and a single renderer.

## Goals / Non-Goals

Keep both cards equal. Preserve image dimensions, external buttons, bot filters and sign-in entries.

## Decisions

Remove the label field from both translations, the site type and the renderer. Drop the unused style. The name now follows the screenshot directly.

## Risks / Trade-offs

Future entries should follow the same format. Check both the catalog and rendered content. No new settings.
