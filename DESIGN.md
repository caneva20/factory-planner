---
name: Factory Planner
description: A compact graphite industrial desktop tool with solid fills, steel framing, and amber selection.
colors:
  accent: "#E2BC77"
  accent-hover: "#EFCC8E"
  background: "#191D21"
  surface: "#30383E"
  surface-raised: "#39434B"
  surface-hover: "#46535E"
  recess: "#20282E"
  field: "#182127"
  border: "#67737B"
  separator: "#47545E"
  control-edge: "#141D23"
  selected-fill: "#514B3E"
  selected-fill-inline: "#504735"
  selected-text: "#FFE0A5"
  foreground: "#EFEEE7"
  foreground-muted: "#BAC3C9"
  danger: "#FFC0AC"
  danger-background: "#512E29"
typography:
  title:
    fontSize: "20px"
    fontWeight: 600
  heading:
    fontSize: "16px"
    fontWeight: 600
  body:
    fontSize: "13px"
  caption:
    fontSize: "12px"
  field-label:
    fontSize: "12px"
    fontWeight: 600
rounded:
  sm: "2px"
  md: "2px"
components:
  button-primary:
    backgroundColor: "{colors.accent}"
    textColor: "#252A2D"
    rounded: "{rounded.sm}"
    height: "36px"
  button-primary-hover:
    backgroundColor: "{colors.accent-hover}"
  button-compact:
    rounded: "{rounded.sm}"
    height: "28px"
  field:
    backgroundColor: "{colors.field}"
    rounded: "{rounded.sm}"
    height: "36px"
  block:
    backgroundColor: "{colors.surface}"
    rounded: "{rounded.md}"
---

# UI design standard

All new UI and UI changes must follow the approved graphite industrial style. This applies to Home, workspace panels, settings, dialogs, menus, and editor components.

This document defines the visual standard. [The component guide](docs/ui-components.md) defines reuse and control behavior. `FactoryPlanner.GraphitePreview` is the executable visual authority for the graphite components. Its Controls, Containers, and Dialogs galleries consume production controls and shared styles. Nodes remains a labeled reference study. [The reference index](docs/mockups/graphite/README.md) identifies supporting HTML studies. Older mockups and existing application styling do not override these rules.

Preserve the executable preview's appearance when consolidating components. HTML studies do not override it. This standard does not authorize an application-wide migration or change product behavior.

## Visual direction

Use compact graphite panels, steel framing, dark recessed control edges with a light top highlight, recessed fields, and amber actions and selection. Factorio informs the framing and settings layout, not the application's game identity. Keep the interface suitable for every supported game.

- Use solid surface fills. Do not use shading gradients, glossy bevels, glass, or selected-node glows.
- Retain restrained edge highlights, shallow inset framing, and subtle header ribs. Avoid stacking multiple heavy frames around the same content.
- Dot-grid and header-rib patterns are allowed. A CSS gradient used to draw a repeating pattern is not surface shading.
- Hover changes color or edge contrast without moving or resizing a control.
- Keep corners close to square. Use 2px for controls and up to 3px for panel frames.
- Use a 4px spacing unit. Standard controls are 36px high, compact controls 28px, and large actions 40px.
- Distinguish hierarchy through grouping, tone, and weight rather than large headings or decorative cards.

## Colors

| Role | Color | Use |
| --- | --- | --- |
| Canvas | `#191D21` | Window and graph background |
| Housing | `#30383E` | Panels and component bodies |
| Header | `#39434B` | Section headers and raised areas |
| Recess | `#20282E` | Lists, wells, and inset groups |
| Field | `#182127` | Editable and read-only inputs |
| Steel | `#67737B` | Panel framing, popup and notice borders, snap marks, and the bottom edge of inputs |
| Control edge | `#141D23` | Border of buttons and segments. Raised controls add a 1px top highlight `#FFFFFF1C` |
| Selected fill | `#514B3E` | Selected navigation and list rows |
| Selected fill, inline | `#504735` | Checked segments and dropdown options |
| Selected text | `#FFE0A5` | Text on a selected fill |
| Separator | `#47545E` | Internal divisions |
| Hover | `#46535E` | Neutral hover surfaces |
| Amber | `#E2BC77` | Primary actions and selection |
| Amber hover | `#EFCC8E` | Primary-action hover |
| Text | `#EFEEE7` | Primary text |
| Muted text | `#BAC3C9` | Labels, metadata, and secondary text |

Amber does not mean warning or failure. Diagnostics have separate treatments and always include text or an icon.

| Severity | Foreground | Background |
| --- | --- | --- |
| Information | `#CCDBE5` | `#283740` |
| Warning | `#F0C58C` | `#45392A` |
| Error | `#FFC0AC` | `#512E29` |
| Success | `#C4D6AE` | `#303F32` |

These are target design tokens, not claims about existing resource names or supported component variants. Put Avalonia brushes in shared theme resources rather than copying hex values into views.

Light and dark themes remain supported. The approved study defines the dark palette; a replacement light palette remains unapproved. Keep existing light-theme resources until a replacement is approved. Preserve theme-aware resources and the same hierarchy, selection, diagnostics, and interaction rules in both themes. New light-theme colors need explicit approval. Do not treat the superseded blue design as the target or apply dark hex values to both themes.

## Typography and icons

Keep the application's UI font. The HTML system-font fallback is not a requirement to change Avalonia fonts.

| Role | Size / weight |
| --- | --- |
| Title | 20px / 600 |
| Section or dialog heading | 16px / 600 |
| Body and standard controls | 13px / 400 |
| Field label | 12px / 600 |
| Caption | 12px / 400 |
| Dense metadata | 11px / 400 |

Use tabular numbers for rates and numeric readouts. Reserve monospace for coordinates and paths where alignment helps. Truncated names and paths must expose their full value through an accessible tooltip or equivalent.

Use `AppIcon` for application icons and `EditorIconRegistry` for editor item icons. Do not draw new inline icon geometry in each view or use text glyphs as icons.

## Interaction rules

- Selection uses a flush amber edge, a selected fill, and selected text, without changing layout. The edge and fill make the selection; neither alone replaces the other. Do not use a detached glow or a side bar as a competing selection language.
- Selected text on its fill measures 6.8:1 (`#FFE0A5` on `#514B3E`) and 7.2:1 (on `#504735`). The amber edge measures at least 4.8:1 against either fill.
- Keyboard focus has a distinct outline. Recessed fields draw it inside the field. Selection alone is not a focus indicator.
- Show default, hover, pressed, selected, disabled, loading, empty, and error states wherever applicable.
- Disabled controls remain legible and explain their unavailability when needed.
- Preserve native keyboard navigation, accessible names, logical tab order, and visible focus.
- Do not rely on color alone for errors, warnings, unsaved state, or availability.
- Keep text contrast at least 4.5:1 and meaningful control boundaries and focus indicators at least 3:1 against adjacent colors.
- Approved exception: the control edge measures 1.4 to 1.7:1 against housing and header fills, and neutral button faces measure 1.5:1 against their housing, so resting controls do not meet the 3:1 boundary rule. Hover and focus must still reach 3:1. Hover brightens the edge to steel (`#9EABB3`, 5.1:1 on housing) and focus uses the amber ring (6.6:1 on housing). Do not rely on the edge alone to show that a control is interactive or in a given state.

## Component rules

### Actions and inputs

Use existing `AppButton`, `IconButton`, `FormField`, and validation controls. Give each action group one primary action. Inputs use recessed solid fills; read-only and disabled are different states. Keep labels and field errors adjacent to their inputs.
Standard graphite text, numeric, and selection fields use a single bottom edge. Use steel at rest, amber on focus, and the diagnostic color for errors. Keyboard focus adds a separate outline; the error edge stays visible.

Style the entire interaction path. A dropdown's closed field, open option list, hovered or focused option, selection, and disabled state must all use the shared theme. Menus, tooltips, and popups inside dialogs follow the same rule and must not clip or appear behind their owner.

### Boolean and exclusive choices

Use the gallery's Autosave-style switch for boolean settings, including grid visibility and disabled options. Do not introduce a second checkbox-style visual for the same purpose. Keep the rectangular track and thumb, clear On/Off state, and Space-key operation.

Use segmented choices or native radio behavior for mutually exclusive values. They remain distinct from boolean switches and must support arrow-key navigation.

### Sliders and numeric values

Use a solid amber filled track, rectangular thumb, and compact settings-row layout. A slider may independently include an editable numeric input, configured snap points, both, or neither.

- Numeric input and slider share one value, range, and unit. Typed values may fall between snap points when the setting's own step permits them.
- Dragging settles on the nearest configured snap point. Each displayed mark is a clickable, keyboard-operable preset.
- Arrow keys move between configured marks when snapping is enabled. Preserve Home/End behavior and ordinary range navigation when no marks are configured.
- Enforce the setting's actual limits and precision. Handle empty or invalid numeric edits without corrupting the value.
- Show units consistently. A reset action, when present, restores that setting's default and updates every readout.

These are presentation rules, not permission to change a setting's domain constraints or add the gallery's example settings to the application.

### Lists, feedback, and dialogs

Use compact rows rather than a grid of cards for plans and recents. Preserve existing content, thumbnails, status meanings, and actions. Selection follows the row edge; hover remains neutral.

Warnings and errors keep their own colors even when their owner is selected. Use a field validation message for a field error, a notice for a surface-level condition, and an empty state with the next useful action when appropriate.

Use the shared dialog frame and actions. Escape closes dismissible overlays, modal focus stays within the dialog, and focus returns to the trigger. Do not invent a dialog for a task that does not need interruption.

### Editor nodes and ports

- Nodes, ports, and connection anchors align to the editor's grid. Horizontal and vertical layouts share the same materials and selection treatment.
- Port tabs sit flush against the appropriate flow side. Keep item names, icons, and rates upright and legible; do not add visible IN/OUT labels.
- Selection follows both the node body and its ports with a consistent, flush amber edge. It must not change bounds, port centers, or wire anchors.
- Preserve existing rotation, stored-position semantics, rate calculation, and connection behavior. Do not replace editor components with generic form controls.
- The HTML studies illustrate a 24px grid. The application component guide specifies a 25px grid. Follow the application's grid contract; this visual approval does not change it.

## Layout and product constraints

Keep the 720px application minimum width usable. Long labels, translated text, validation errors, popups, and settings rows must not hide actions or force window overflow. The gallery's narrow web layout is a stress test, not a new mobile application requirement.

Home remains a centered single column, at most 920px wide, with 28px side padding. Recents remain two-line rows with game identity, unavailable reasons, and a non-destructive Forget action. The read-only Continue preview is hidden when a plan has no nodes. Do not use this visual standard to change navigation, persistence, or factory lifecycle behavior.

## Implementation and review

Theme existing controls in `FactoryPlanner.UI/Styles` and reuse `FactoryPlanner.UI/Controls`. Do not create a second component library, a separate package, or a wrapper for every native Avalonia control. Keep graph behavior in editor components while sharing material, typography, focus, and selection resources.

Before completing UI work:

1. Compare the affected surface with the approved graphite studies, including open popups and disabled states.
2. Verify keyboard operation, focus, validation, and the setting's real value constraints.
3. Inspect affected light and dark surfaces at default and minimum application sizes.
4. Run and review the relevant [headless visual tests](docs/visual-regression-testing.md). Existing baselines describe current rendering, not permission to retain superseded styling.
5. Update shared guidance if an explicitly approved decision changes the standard. Do not approve snapshots merely to make a test pass.
