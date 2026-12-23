# Design

## Context

The empty catalog currently expects sign-in policies for every entry. Levelwise is served through Dalan. Hubertus uses separate hosting.

## Goals / Non-Goals

Show both sites without inventing account policies. Keep bot review and login behavior unchanged.

## Decisions

Distinguish site previews by kind within the existing file. Reserve Built with Dalan for sign-in integrations. Use a neutral Sites heading above the bot filter and a label on each card. Use the existing card and external button with two columns on wide screens.

## Risks / Trade-offs

Local public screenshots avoid third-party requests but need manual updates when a site changes. No new settings.
