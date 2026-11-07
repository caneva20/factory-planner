---
name: Factory Planner
description: A flat, compact desktop tool for planning production chains, in cool greys with one blue accent.
colors:
  accent: "#087BFF"
  accent-hover: "#0A76F0"
  accent-soft: "#E2F0FF"
  accent-border: "#8FC4FF"
  background: "#F6F7F9"
  surface: "#FFFFFF"
  surface-raised: "#EDF0F4"
  surface-hover: "#E9EDF3"
  field: "#FAFBFC"
  border: "#D7DCE4"
  foreground: "#181B21"
  foreground-muted: "#687180"
  danger: "#B42318"
  danger-hover: "#941D14"
typography:
  title:
    fontSize: "20px"
    fontWeight: 600
  heading:
    fontSize: "15px"
    fontWeight: 600
  body:
    fontSize: "12px"
  caption:
    fontSize: "11px"
  field-label:
    fontSize: "12px"
    fontWeight: 600
rounded:
  sm: "4px"
  md: "6px"
components:
  button-primary:
    backgroundColor: "{colors.accent}"
    textColor: "#FFFFFF"
    rounded: "{rounded.md}"
    padding: "12px 5px"
  button-primary-hover:
    backgroundColor: "{colors.accent-hover}"
  button-compact:
    rounded: "{rounded.sm}"
    padding: "9px 4px"
    height: "28px"
  field:
    backgroundColor: "{colors.field}"
    rounded: "{rounded.md}"
    height: "38px"
  block:
    backgroundColor: "{colors.surface}"
    rounded: "{rounded.md}"
---

# Design System: Factory Planner

## Overview

**Creative North Star: "The Workshop Bench"**

Factory Planner is a desktop tool that people open every session to get back to work. It should feel like a native application: flat, compact, quiet, with the player's factories as the only content that matters. Chrome stays thin so the node canvas and the factory list carry the screen.

The system sits between a web dashboard and a CAD program. It takes the web's clear reading order and generous Continue action, and the CAD's flat edges and density. It avoids soft cards, hero headings, shadows and hover lift on one side, and panel title bars, property grids and status-bar clutter on the other.

**Key Characteristics:**
- Flat surfaces separated by 1px rules, not shadows.
- Small radii (4–6px).
- One accent colour, used for the primary action and selection.
- Dense, two-line list rows instead of tables or cards.
- Light and dark themes with the same structure.

## Colors

A cool-grey neutral ramp with a single saturated blue accent. Meaning beyond that comes from small swatches, not fills.

### Primary
- **Signal Blue** (#087BFF): primary buttons, focus and selection. Hover is #0A76F0. Its soft tint (#E2F0FF) and border (#8FC4FF) mark selected rows and the drag-over state.

### Neutral
- **Cool Paper** (#F6F7F9): window background.
- **Clean Sheet** (#FFFFFF): bordered blocks such as the Continue block.
- **Raised Grey** (#EDF0F4) and **Hover Grey** (#E9EDF3): raised areas and row hover.
- **Field Wash** (#FAFBFC): text input background.
- **Hairline** (#D7DCE4): every border and row separator.
- **Ink** (#181B21): primary text. **Slate** (#687180): secondary text and metadata.

### Semantic
- **Fault Red** (#B42318): missing or unsupported factories and destructive actions. Hover is #941D14.

### Named Rules
**The One Accent Rule.** Blue marks the single most useful action on a screen and the current selection. Everything else is neutral.

**The Swatch Rule.** A game is identified by a 10px rounded swatch whose hue derives from the game id. Never tint a whole row or tile with it.

**Dark Theme.** Dark keeps the same roles on a near-black ramp (background #161719, surface #1C1D20, border #32343A, text #F4F4F5, muted #92959D). The accent stays #087BFF. Fault red lightens for text (#FF9C94).

## Typography

**Font:** the Avalonia default UI font (Inter on current builds), with monospace only for numeric readouts and paths in the editor.

**Character:** small, plain and tight. Hierarchy comes from weight and tone more than size.

### Hierarchy
- **Title** (600, 20px): the current factory name and first-run heading.
- **Heading** (600, 15px): the app name and section headers.
- **Body** (400, 12px): default text and buttons.
- **Caption** (400, 11px): metadata such as game, plan count, times and paths.
- **Field label** (600, 12px): form labels.

### Named Rules
**The Tone Over Size Rule.** Separate primary from secondary text with weight and the muted colour first, and with size last.

## Layout

Home is a single column, at most 920px wide and centred, with 28px side padding. Vertical rhythm is 20px between the top bar, the Continue block and the list. The column shrinks to the 720px minimum window width without changing structure, so no breakpoint rearranges it. Long names and paths trim with an ellipsis.

Recents are rows, not a grid: a 10px swatch, a bold name over a muted summary, and the time on the right. A thin top rule opens the list and each row ends with a 1px separator.

## Elevation & Depth

Flat. Depth comes from 1px borders and tonal steps (background, surface, raised, hover). The only shadow is the selected-node glow in the editor, which is state feedback and not decoration. Hover is a background tint with no movement.

### Named Rules
**The Flat Rule.** No shadows or lift on Home or in app chrome.

## Shapes

Corners are small and consistent: 6px for blocks, standard buttons, fields and the drop overlay; 4px for compact buttons and icon buttons; 2px for swatches. List rows are square and run edge to edge inside their separators. Borders are always 1px.

## Components

### Buttons
- **Shape:** 6px radius standard (min height 32px), 4px compact (28px), large 38px.
- **Primary:** Signal Blue fill, white text. **Secondary:** bordered neutral. **Danger:** Fault Red fill.
- **Use:** one Primary per area. Compact buttons sit in the top bar, and standard buttons inside blocks.

### Icon buttons
- 26px square, 4px radius, muted icon that darkens on hover. Row actions appear on hover or keyboard focus only.

### Recent factory row
- Two lines: bold name, muted `Game Version Variant · N plans`. Time on the right is replaced by Show in folder and Forget on hover.
- Unavailable rows have a grey swatch, show the reason in Fault Red with an alert icon, drop the time and keep Forget visible.

### Continue block
- One bordered surface (6px radius, 1px Hairline) for the most recent available factory. A 200×130 read-only graph preview of the selected plan sits on the left (plain node boxes and wires, no text). On the right: last opened, name, game and plan count, up to three plan names with "+N more", path, then Continue and Show in folder. The preview is hidden when the plan has no nodes.

### Inputs
- 38px fields with Field Wash background, 1px Hairline border and 6px radius. The Home filter uses a 30px height.

## Do's and Don'ts

### Do:
- **Do** keep the most likely action to one click and give it the accent.
- **Do** use rules and tonal steps for separation.
- **Do** keep every Home layout valid at 720px wide.
- **Do** show an unavailable factory with its reason and a non-destructive Forget.

### Don't:
- **Don't** use shadows, hover lift or soft rounded cards on Home.
- **Don't** use tables, column headers or property grids for recents.
- **Don't** add eyebrow labels, nested cards or gradient text.
- **Don't** tint rows or blocks with a game colour.
- **Don't** hard-code widths for Home content.
