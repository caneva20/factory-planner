# UI component guide

All new UI and UI changes follow [the graphite design standard](../DESIGN.md) and [the approved studies](mockups/graphite/README.md). This guide documents existing control APIs and the target presentation. The approved HTML does not mean those styles or optional behaviors have already been implemented in Avalonia.

Use the controls in `FactoryPlanner.UI.Controls` for application UI. Add this namespace to AXAML files:

```xml
xmlns:controls="clr-namespace:FactoryPlanner.UI.Controls"
```

Prefer component properties over local style classes, brushes, font settings, and icon geometry.

Theme the existing library and native Avalonia controls through `FactoryPlanner.UI/Styles`. Do not add another library, a separate package, or a wrapper for each native control. Editor behavior stays in editor components; material, typography, focus, and selection belong in shared resources.

## Production graphite styling

`FactoryPlanner.UI/Styles/Graphite.axaml` provides opt-in dark brushes and styles for native fields, switches, sliders, dropdown options, buttons, tooltips, and keyboard focus. Settings includes it in its window styles:

```xml
<StyleInclude Source="/Styles/Graphite.axaml" />
```

Keep the include scoped to the adopting view. It is not an application-wide theme migration or a light palette. Settings retains its existing forced-dark appearance regardless of the selected application theme.

Use `Classes="graphite"` on `ActionInputField` within that scope to apply the shared field and action brushes. Slider numeric inputs and `slider-mark` preset buttons remain adjacent native controls. Settings owns their synchronization and current-preset state.

## Required presentation

- Solid graphite fills, restrained edge highlights, steel framing, recessed fields, and near-square corners. No surface shading gradients or selection glows.
- Flush amber selection edge with a selected fill, without layout movement. Keep keyboard focus distinct and diagnostic colors separate.
- Use the Autosave-style rectangular switch for boolean settings, not a second checkbox-style appearance. Retain native switch semantics, keyboard operation, and disabled states.
- Sliders may independently show a numeric input and configured snap points. Keep one synchronized value. Marks are clickable presets; dragging snaps on release. Typed values may fall between marks if the domain permits them. See `DESIGN.md` for keyboard, bounds, and reset rules.
- Style dropdown option lists and menu popups, including hover, focus, selection, disabled state, and use within dialogs. Styling only the closed field is incomplete.
- Preserve both supported themes. The approved dark palette does not authorize hardcoded dark brushes in light UI.

## Reference-to-control mapping

| Approved specimen | Existing implementation owner | Boundary |
| --- | --- | --- |
| Buttons and icon actions | `AppButton`, `IconButton` | Reuse semantic variants and sizes |
| Text, fields, and errors | `AppText`, `FormField`, `ValidationMessage`, `ActionInputField` | Hosts own values and validation decisions |
| Dropdowns and numeric inputs | Native `ComboBox`, `NumericUpDown`, shared styles | Preserve native input and popup behavior |
| Boolean settings | Native `ToggleSwitch`, shared styles | Use the Autosave appearance; do not change exclusive choices into switches |
| Slider and optional controls | Native `Slider` with adjacent numeric input and preset actions as needed | Optional composition is a target contract, not a new existing control API |
| Lists and status | Native list styles, existing sidebar rows, `PlanStatusIndicator` | Retain domain status meanings and commands |
| Feedback and empty content | `InlineNotice`, `EmptyState`, `ValidationMessage` | Gallery severity variants are design targets, not existing API guarantees |
| Dialogs and menus | `DialogService`, `DialogWindow`, `DialogBody`, `DialogActions`, native menus | Preserve focus, dismissal, and owner positioning |
| Graph elements | Existing editor controls | Share theme resources, not graph behavior |

When an optional behavior needs implementation, use the smallest composition that fits confirmed consumers. Do not copy HTML event handling into view code or invent control properties that the current API does not expose.

## Actions

Use `AppButton` for ordinary actions. Set both the semantic variant and size when the default does not express the action.

```xml
<controls:AppButton Variant="Primary"
                    Size="Large"
                    Content="Create Factory"
                    Command="{Binding CreateCommand}"
                    IsDefault="True" />

<controls:AppButton Variant="Danger"
                    Size="Compact"
                    Content="Remove"
                    Command="{Binding RemoveCommand}" />
```

Variants are `Neutral`, `Primary`, `Secondary`, and `Danger`. Sizes are `Compact`, `Standard`, and `Large`.

Use `IconButton` for icon-only actions. `Label` supplies the tooltip and automation name.

```xml
<controls:IconButton Label="Close" Command="{Binding CloseCommand}">
    <controls:AppIcon Width="10" Height="10" Icon="Close" />
</controls:IconButton>
```

Keep native `Button` for structural interaction such as a whole card or row. Caption buttons and editor zoom controls also keep their specialized behavior.

## Text

Use `AppText` for application-level semantic text. `Role` controls hierarchy; `Tone` controls color.

```xml
<controls:AppText Role="Title" Text="Factory Planner" />
<controls:AppText Role="Body"
                  Tone="Muted"
                  Text="Choose a factory to continue."
                  TextWrapping="Wrap" />
<controls:AppText Role="Caption" Tone="Error" Text="The plan could not be loaded." />
```

| Role | Use |
| --- | --- |
| `Title` | Screen or major surface title |
| `Heading` | Section or dialog heading |
| `Body` | Default content and instructions |
| `Caption` | Supporting metadata and compact messages |
| `FieldLabel` | Form labels |
| `Overline` | Compact uppercase-style labels |

Tones are `Default`, `Muted`, and `Error`. Standard `TextBlock` properties such as wrapping, trimming, alignment, and visibility remain available.

Keep native `TextBlock` inside a component when it must inherit state from a parent control. Editor node, port, group, coordinate, and badge text remains specialized.

## Forms And Validation

Use `FormField` when a label, input, and field-owned validation message form one unit. Apply `field-control` to standard text, selection, and numeric inputs.

```xml
<controls:FormField Label="Factory name"
                    ValidationMessage="{Binding FactoryNameError}">
    <controls:FormField.FieldContent>
        <TextBox Classes="field-control"
                 Text="{Binding FactoryName}" />
    </controls:FormField.FieldContent>
</controls:FormField>
```

Use `ValidationMessage` by itself when the error belongs to a dialog or form rather than one field. An empty `Text` value hides the control.

```xml
<controls:ValidationMessage Text="{Binding ValidationError}" />
```

Keep validation state and validation decisions in the host view model or control.

## Sections And Feedback

Use `SectionHeader` for a section title and optional action. The caller owns section content and navigation.

```xml
<controls:SectionHeader Title="Plans">
    <controls:SectionHeader.ActionContent>
        <controls:AppButton Variant="Primary"
                            Size="Compact"
                            Content="New Plan"
                            Command="{Binding CreatePlanCommand}" />
    </controls:SectionHeader.ActionContent>
</controls:SectionHeader>
```

Use `InlineNotice` for warning callouts. Its current styling is warning-oriented; the gallery's information, error, and success treatments are target variants, not existing severity APIs. Do not present an error with warning styling. The default is compact; `banner` spans a surface edge.

```xml
<controls:InlineNotice Message="This plan uses a different factory version." />
<controls:InlineNotice Classes="banner"
                       Message="{Binding MismatchMessage}"
                       IsVisible="{Binding IsMismatch}" />
```

Use `EmptyState` when a collection or surface has no content. The `compact` modifier produces a one-line empty state.

```xml
<controls:EmptyState Title="No plan selected"
                     Description="Choose a plan from the sidebar." />
<controls:EmptyState Classes="compact" Title="No plans yet." />
```

Use `ValidationMessage` for field errors, not `InlineNotice`.

## Navigation And Icons

Use `NavigationRailItem` for workspace activity navigation.

```xml
<controls:NavigationRailItem Label="Plans"
                             Icon="Plans"
                             IsActive="{Binding IsPlansActive}"
                             Command="{Binding ShowPlansCommand}" />
```

Use `AppIcon` for application icons. Callers control size and foreground.

```xml
<controls:AppIcon Width="16"
                  Height="16"
                  Icon="OpenFolder"
                  Foreground="{DynamicResource AppMutedForegroundBrush}" />
```

Available icons are `Add`, `CreateFolder`, `OpenFolder`, `Home`, `Recent`, `Close`, `Plans`, `Trash`, `FactorySettings`, `PlanSettings`, and `Plan`. Add new application geometry to `AppIcon`; keep editor product icons in `EditorIconRegistry`.

## Dialogs

Use `DialogService` for information, confirmation, and text-input dialogs. Pass a control attached to the owner window.

```csharp
var confirmed = await DialogService.Confirm(
    this,
    "Move Plan to Trash",
    "Move this plan to trash?",
    "Move to Trash"
);
```

Create a specialized dialog only when the result or layout differs from the shared dialogs. Derive from `DialogWindow`, wrap content in `DialogBody`, and place actions in `DialogActions`.

```xml
<controls:DialogWindow xmlns="https://github.com/avaloniaui"
                       xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml"
                       xmlns:controls="clr-namespace:FactoryPlanner.UI.Controls"
                       x:Class="FactoryPlanner.UI.Views.ExampleDialog"
                       Width="440">
    <controls:DialogBody Spacing="18">
        <controls:AppText Text="Dialog content" TextWrapping="Wrap" />
        <controls:DialogActions>
            <controls:AppButton Variant="Secondary" Content="Cancel" IsCancel="True" />
            <controls:AppButton Variant="Primary" Content="Apply" IsDefault="True" />
        </controls:DialogActions>
    </controls:DialogBody>
</controls:DialogWindow>
```

Present specialized dialogs with `DialogService.Show<TResult>(source, dialog)`. Keep domain decisions in the caller.

## List Rows

Use the focused row control with its matching item view model:

| Control | Data context | Purpose |
| --- | --- | --- |
| `PlanPreviewControl` | `PlanPreview` | Read-only, text-free node and wire thumbnail used in the Home Continue block and, with `IsCompact`, in Plans panel rows |
| `RecentFactoryRow` | `RecentFactoryItemViewModel` | Two-line recent factory row with hover actions; unavailable factories show their reason and Forget |
| `PlanSidebarRow` | `PlanSidebarItemViewModel` | Thumbnail row with name, node count, status glyph, context actions, and load errors |
| `TrashSidebarRow` | `TrashSidebarItemViewModel` | Restorable and unavailable trash entries |

Declare `xmlns:viewModels="clr-namespace:FactoryPlanner.UI.ViewModels"` on the host before using compiled row templates.

```xml
<ItemsControl ItemsSource="{Binding Plans}">
    <ItemsControl.ItemTemplate>
        <DataTemplate x:DataType="viewModels:PlanSidebarItemViewModel">
            <controls:PlanSidebarRow />
        </DataTemplate>
    </ItemsControl.ItemTemplate>
</ItemsControl>
```

Construct item view models in the host and pass operation delegates to their constructors. Rows own presentation and commands; hosts own dialogs, persistence, error handling, and domain mutations.

Screens follow the same split. `HomeViewModel`, `CreateFactoryViewModel`, and `WorkspaceSidebarViewModel` own lists, form state, and visibility flags. Their views keep only platform work such as folder pickers, drag and drop, and dialogs, and pass it in as delegates.

## Metadata

Use `MetadataField` for a label/value pair. Use `WorkspaceMetadataSummary` with `WorkspaceMetadataSummaryViewModel` for the complete factory or plan metadata block.

```xml
<controls:MetadataField Label="VERSION" Value="{Binding VersionName}" />
```

## Specialized Controls

Editor nodes use `NodeLayout` for body bounds, port placement, and wire anchors on
the fixed 25 px grid. `NodePortView` places tabs on the flow sides and keeps
labels and icons upright.
The approved study's 24px example grid does not change this application contract.
Use graphite housings and flush, consistent amber selection on both body and ports.
Keep port tabs attached to the flow sides, align bounds and anchors to the grid,
and do not add visible IN/OUT labels or detached selection glows. Check horizontal
and vertical layouts without changing persisted position or rotation semantics.
Tint port housings with the item color over the graphite fill. Warning and error
housings use the highest-severity fill instead of item tint, including on hover.
Preserve product icons, item-colored sockets, and amber interaction outlines.
Wire sockets are 10 px
deep and 20 px wide, centered on the existing anchors in every orientation.
Select nodes by their body bounds, not the complete rectangle around the ports.
The machine-icon bay alone opens recipe or boundary editing by click, Enter, or
Space. Keep recipe text stable on hover and preserve dragging from the body.
Display existing port `ValueLabel` strings without calculating replacement rates.
Missing labels show a presentation-only sample of 1/s, converted to the selected
rate unit and marked SAMPLE. Never save sample rates into the model.
Keep the numeric rate at 13 px and any existing slash suffix at 9 px without
changing the label content.

Machine counts use `FactoryPlanner.UI/Styles/NodeCountStyles.axaml`, also linked
into the standalone preview as an Avalonia resource. The 18 px count field has a
transparent resting border, graphite hover and focus states, an outer keyboard
focus adorner, and an error border for invalid drafts. Every authored capacity
count has a small amber indicator, including `1`. Computed target-driven counts
are read-only and have no indicator. Enter or blur commits a valid authored count;
Escape restores the saved value. Counts must be above zero and at most 1,000,000.
Preserve authored decimal precision and keep it separate from computed counts.

`R` cycles flow right, down, left, and up. Persisted `Horizontal` and `Vertical`
values retain their rightward and downward meanings; node positions remain the
unsnapped top-left of the complete node bounds. Rotation changes those bounds
without moving the stored position. Wires use `ConnectionPathView` and the user's
selected connection style.

Do not replace these controls with generic application primitives:

| Control or pattern | Reason |
| --- | --- |
| `NodeView`, `NodePortView`, `GroupView`, `ConnectionPathView` | Editor domain presentation and direct manipulation |
| `GridCanvas`, `CanvasReadout`, and `CanvasZoomStrip` | Editor rendering, coordinate readout, and the right-edge zoom, fit and grid strip |
| `WindowTitleBar` | Custom window chrome, breadcrumbs, and the application menu |
| `PlanStatusIndicator` | Unsaved dot, draft dashed ring, and version-mismatch triangle, each with a tooltip; saved plans show nothing |
| Native `MenuItem` | Platform menu behavior |
| Structural card, row, caption, and toggle buttons | Their containing surface owns interaction and state |

Add a component only when it gives repeated behavior or presentation one clear owner. Do not extract layout solely to shorten a view.

## Review UI changes

Check the relevant specimens in `docs/mockups/graphite/components.html` and the node study, not an older mockup's palette. Exercise keyboard focus, switches, numeric edits, clickable slider marks, open dropdowns, menus, dialog dismissal, and reset behavior where applicable. Verify default, minimum-size, light, and dark rendering with the [headless visual tests](visual-regression-testing.md). Review intentional snapshot changes against `DESIGN.md`; existing baselines are not the design authority.
