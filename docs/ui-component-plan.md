# UI Component Plan

Status: authoritative planning source for reusable UI work in `FactoryPlanner.UI`. Update this document when component boundaries, delivery order, or verification requirements change.

## Goal

Make new application UI easy to build and consistent by giving developers a small, discoverable set of reusable controls for actions, text, forms, feedback, navigation, dialogs, and repeated rows.

The work must remove duplicated and near-duplicated presentation without replacing it with controls that only relocate one-off markup.

## Component Model

The reusable UI layer has three levels:

1. Primitive controls inherit native Avalonia controls and expose explicit presentation properties. Examples include `AppButton`, `AppText`, `IconButton`, and `AppIcon`.
2. Composite controls own repeated multi-element structures. Examples include `FormField`, `SectionHeader`, `EmptyState`, and `InlineNotice`.
3. Domain controls own repeated application concepts and their presentation behavior. Examples include `PlanSidebarRow` and `RecentFactoryRow`.

Styles, control themes, colors, and typography resources support these controls. Callers should use component properties instead of remembering combinations of style classes and inline values.

## Extraction Rules

- Extract a primitive when multiple screens need the same semantic role and native behavior.
- Extract a composite when the same multi-element structure appears at least twice with the same intent, or when new instances are an expected product operation.
- Extract a domain row when an item template combines state, commands, accessibility, and multiple visual states.
- Preserve native Avalonia behavior, including commands, bindings, focus, accessibility, default and cancel actions, and control theme states.
- Use Avalonia styled or direct properties for reusable control APIs.
- Use CommunityToolkit.Mvvm for mutable presentation state and commands when it reduces code-behind.
- Do not add a view model that only mirrors static control content.
- Do not extract arbitrary `Grid`, `Border`, or `StackPanel` layouts solely to shorten a view.
- Do not generalize components with different intent because their current markup looks similar.
- Replace every matching existing use when introducing a shared primitive. Partial migrations leave competing UI APIs.
- Complete and verify one component slice before starting the next.

## Existing Foundation

Retain these shared primitives and composites:

- `AppButton`
- `AppText`
- `IconButton`
- `AppIcon`
- `ValidationMessage`
- `EmptyState`
- `InlineNotice`
- `FormField`
- `MetadataField`
- `SectionHeader`
- `WorkspaceMetadataSummary`
- `NavigationRailItem`
- `DialogWindow`
- `DialogBody`
- `DialogActions`
- `DialogService`

Retain these focused domain components:

- `PlanStatusIndicator`
- `PlanSidebarRow`
- `TrashSidebarRow`
- `RecentFactoryRow`
- `HomeActionContent`

`HomeActionContent` is reusable within Home actions, not an application-wide button primitive.

Existing `Colors.axaml`, `Buttons.axaml`, `Forms.axaml`, `IconButton.axaml`, and `Typography.axaml` remain implementation resources. Further work should focus on component APIs rather than moving styles between files.

## Initial Findings

The initial audit found:

- Ordinary actions using native `Button`, class combinations, inline dimensions, and dialog defaults.
- Application text mixing semantic classes with inline font sizes, weights, and colors.
- Section headings and optional actions assembled separately in Home and the workspace sidebar.
- Form validation assembled separately in `CreateFactoryPanel` and `TextInputDialog`.
- Available-plan, unavailable-plan, and trash item templates embedded in `WorkspaceSidebar` alongside event routing.
- Plan state represented by three overlapping status dots plus a separate mismatch marker.
- Application-level SVG geometry embedded in the title bar, workspace navigation, plan rows, Home, and form actions.

## Delivery Order

### 1. AppButton

Add an `AppButton` that inherits `Button` and preserves the native Button style key.

Expose:

- `Variant`: neutral, primary, secondary, and danger.
- `Size`: compact, standard, and large.

Migrate ordinary actions in dialogs, forms, metadata summaries, and the workspace sidebar. Keep structural card buttons, row buttons, caption buttons, toggle rows, menu items, and zoom controls specialized.

Acceptance:

- Callers no longer combine `action-primary`, `action-secondary`, `action-form`, or `action-compact` classes.
- Dialog default, cancel, and destructive actions have explicit semantic variants.
- Commands, click handlers, `IsDefault`, `IsCancel`, enabled state, and arbitrary content continue to work.

### 2. AppText

Add an `AppText` that inherits `TextBlock` and preserves the native TextBlock style key.

Expose independent properties:

- `Role`: title, heading, body, caption, field label, and overline.
- `Tone`: default, muted, and error.

Migrate semantic text in the application shell, dialogs, forms, Home, and workspace sidebar. Keep editor coordinates, node text, port values, badges, and icon glyphs specialized.

Acceptance:

- New semantic text does not require typography class combinations.
- Existing wrapping, trimming, alignment, binding, and visibility behavior remains available.
- Role controls hierarchy; tone controls semantic color without duplicating roles.

### 3. SectionHeader

Add a composite section header with a title and optional action content.

Use it for:

- Plans
- Trash
- Factory Settings
- Plan Settings
- Recent Factories

Acceptance:

- Section title spacing and hierarchy have one owner.
- Optional actions remain native controls supplied by the caller.
- The component does not own section content or screen-specific navigation.

### 4. Form Validation

Add a reusable `ValidationMessage` and integrate it with `FormField` where a field owns the error.

Migrate validation in `CreateFactoryPanel` and `TextInputDialog`.

Acceptance:

- Error typography, wrapping, visibility, and spacing have one owner.
- Validation state remains in the host view model or host control.
- `InlineNotice` remains reserved for warning and error callouts, not field validation.

### 5. PlanStatusIndicator

Replace the three overlapping `StatusDot` controls and separate mismatch marker with one plan-status component.

Acceptance:

- Saved, dirty, draft, and mismatch states have accessible names and tooltips.
- The control receives semantic state rather than a caller-selected brush.
- State colors and geometry have one owner.

### 6. PlanSidebarRow

Extract available and unavailable plan presentation from `WorkspaceSidebar` into a bound row control.

Move selection, rename, trash, retry, and remove-reference commands into an item view model using CommunityToolkit.Mvvm.

Acceptance:

- The row owns selected, saved, dirty, draft, mismatch, and unavailable presentation.
- `WorkspaceSidebar` no longer inspects row sender types for plan actions.
- Domain operations and dialog decisions remain outside the reusable row control.

### 7. TrashSidebarRow

Extract trash item presentation and restore command routing into a bound row control and item view model.

Acceptance:

- Available and unavailable trash states have one presentation owner.
- Restore availability is explicit and accessible.
- `WorkspaceSidebar` no longer inspects row sender types for restore actions.

### 8. Application Icon Catalog

Expand `AppIconName` to cover application-level icons still embedded as SVG geometry.

Migrate title-bar navigation, workspace navigation, plan rows, Home supporting icons, and form actions. Keep editor-specific icons in `EditorIconRegistry`.

Acceptance:

- Application AXAML contains no repeated or semantically named inline icon geometry.
- Callers control icon size and foreground.
- Icon geometry has one application-level owner.

### 9. Convergence Audit

Review every AXAML and code-behind file after the migrations.

Require a documented reason for each remaining:

- Direct ordinary `Button`
- Semantic `TextBlock`
- Inline application icon
- Manually assembled form label or validation message
- Repeated list-row structure
- Presentation-only event handler that could be an MVVM command

Do not extract editor-specific controls unless the audit finds a repeated concept with the same behavior and intent.

Audit result:

- All ordinary actions use `AppButton`. Four direct `Button` controls remain because they own structural interaction: the two Home action cards, the `RecentFactoryRow` row surface, and the `EditorStatusBar` zoom-reset surface.
- All application-level semantic text uses `AppText`. Native `TextBlock` remains inside `HomeActionContent`, `EmptyState`, `InlineNotice`, and `PlanStatusIndicator` because those controls own state-dependent or component-specific text presentation. Button-content labels remain native so they inherit button foreground. Editor node, port, group, and coordinate text remains specialized.
- Application icons use `AppIcon`, including the New Plan add icon. Native title-bar shapes implement operating-system chrome, `PlanStatusIndicator` owns its mismatch glyph, zoom controls own their glyphs, and editor product icons remain in `EditorIconRegistry`.
- Form labels and field validation use `FormField` and `ValidationMessage`. Dialog prompts are instructions rather than field labels.
- Home recents, plans, and trash use `RecentFactoryRow`, `PlanSidebarRow`, and `TrashSidebarRow`. Remaining repeated visual collections belong to the specialized editor surface.
- Row, navigation, metadata, and trash actions use MVVM commands. Dialog handlers close typed window results; title-bar and menu handlers integrate native window controls; Home, factory creation, and plan creation handlers own platform or domain workflows; editor handlers implement direct-manipulation behavior. Moving these handlers to presentation view models would add forwarding layers without relocating presentation state.

The audit found no further reusable component boundary. It replaced the remaining application add glyph with `AppIcon` and the `ViewLocator` diagnostic text with `AppText`.

### 10. Usage Guide

Add a concise component reference with XAML examples for actions, text roles, form fields, validation, notices, empty states, navigation, dialogs, icons, and list rows.

The guide must identify specialized controls that should not be replaced with generic primitives.

## Explicit Boundaries

- `NodeView`, `NodePortView`, `GroupView`, `ConnectionPathView`, `GridCanvas`, and editor-specific readouts remain specialized.
- `MenuItem` remains a native Avalonia control.
- Complex cards, rows, and toggles may contain native buttons when the containing component owns their context-specific behavior.
- Generic controls do not make domain decisions, resolve workspace state, or construct domain-specific dialogs.
- A new component must improve reuse, consistency, discoverability, accessibility, or ownership. Reducing line count alone is insufficient.

## Verification

For every component slice:

1. Build `FactoryPlanner.UI/FactoryPlanner.UI.csproj`.
2. Run the full test suite.
3. Inspect the diff for competing old and new APIs.

After `AppButton` and `AppText`, manually verify light and dark themes.

After the sidebar row work, use headless visual tests at 720x480 and the default window size to verify:

- Plans, Trash, Factory Settings, and Plan Settings navigation
- Available, unavailable, selected, saved, dirty, draft, and mismatched plan states
- Keyboard focus, tooltips, context menus, and commands
- Empty states and long text trimming or wrapping

The established automated baseline is a successful UI build with four AVLN3001 warnings, 82 passing core tests, and 8 passing headless visual tests. Treat any change to that baseline as a new finding to investigate.
