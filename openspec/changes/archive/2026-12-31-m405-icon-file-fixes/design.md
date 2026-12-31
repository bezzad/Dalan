# Design

## Context

The dashboard previews simple shapes locally. The server rebuilds each SVG and sends it to the isolated PNG converter.

## Goals / Non-Goals

Accept plain icons from drawing tools and match the converter in both colour modes. Existing PNGs, API fields, limits and settings stay unchanged.

## Decisions

- Keep CSS checks on style rules and drawing attributes. Names and discarded attributes still go through the URL check. Allow only the no-effect value `none` for marker and filter declarations.
- Rebuild simple shapes without class names. With own colours, default to black for `currentColor`. With tint, use the button text colour. The file picker uses the shared `--control-line` border.

- Size inline rows from the icon names in the message. A decoded image can disappear after a rename or removal. Three buttons need room for their text even when all images are gone.

## Risks / Trade-offs

A class may refer to a stylesheet. An SVG containing styles still waits for the server preview. Converter tests cover accepted files and unsafe variants. Browser tests check both colour modes.
