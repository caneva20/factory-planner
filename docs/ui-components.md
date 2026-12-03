# UI component guide

All new UI and UI changes follow [the graphite design standard](../DESIGN.md). `FactoryPlanner.GraphitePreview` is the executable visual reference. Its Controls, Containers, and Dialogs galleries use production controls and shared styles; Nodes remains a labeled reference study. The [approved HTML studies](mockups/graphite/README.md) provide supporting design context, not a competing implementation.

Use the controls in `FactoryPlanner.UI.Controls` for application UI. Add this namespace to AXAML files:

```xml
xmlns:controls="clr-namespace:FactoryPlanner.UI.Controls"
```

Prefer component properties over local style classes, brushes, font settings, and icon geometry.

Theme the existing library and native Avalonia controls through `FactoryPlanner.UI/Styles`. Do not add another library, a separate package, or a wrapper for each native control. Editor behavior stays in editor components; material, typography, focus, and selection belong in shared resources.

## Production graphite styling

`FactoryPlanner.UI/Styles/GraphiteControls.axaml` owns shared native-control rules for fields, switches, sliders, dropdown options, lists, menus, tooltips, and keyboard focus. `Buttons.axaml` owns production button templates and states. Adopt styling through the shared includes, not by copying it into a view.

Use the complete component treatment for new graphite consumers:

```xml
<StyleInclude Source="/Styles/GraphiteComponents.axaml" />
```

`GraphiteComponents.axaml` includes the theme-aware native styles, component tokens, and `Buttons.Graphite.axaml`. `AppButton` retains its `Variant` and `Size` API. `ButtonDefaults.axaml` preserves legacy defaults outside this opt-in scope, including Home. Screens arrange controls and select supported variants; they do not override component internals.

Settings uses the fixed-dark wrapper:

```xml
<StyleInclude Source="/Styles/Graphite.axaml" />
```

Workspace views and separate workspace dialogs use `GraphiteComponents.axaml`. The shared titlebar uses only the theme-aware native-control wrapper and its scoped icon-button treatment:

```xml
<StyleInclude Source="/Styles/GraphiteTheme.axaml" />
```

Keep includes scoped to the adopting view. Separate dialog windows need their own include. `GraphiteTheme.axaml` supplies theme-aware native-control styling without the complete component treatment. `Graphite.axaml` keeps Settings dark regardless of the application theme. Neither wrapper changes application-wide resources.

Use `Classes="graphite"` on `ActionInputField` within that scope to apply the shared field and action brushes. Settings retains its existing native slider composition and synchronization. Use `ValueSlider` for reusable slider composition in new consumers.

## Required presentation

- Solid graphite fills, restrained edge highlights, steel framing, recessed fields, and near-square corners. No surface shading gradients or selection glows.
- Flush amber selection edge with a selected fill, without layout movement. Keep keyboard focus distinct and diagnostic colors separate.
- Use the Autosave-style rectangular switch for boolean settings, not a second checkbox-style appearance. Retain native switch semantics, keyboard operation, and disabled states.
- Sliders may independently show a numeric input and configured snap points. Keep one synchronized value. Marks are clickable presets; dragging snaps to configured marks. Typed values may fall between marks if the domain permits them. See `DESIGN.md` for keyboard, bounds, and reset rules.
- Style dropdown option lists and menu popups, including hover, focus, selection, disabled state, and use within dialogs. Styling only the closed field is incomplete.
- Preserve both supported themes. The approved dark palette does not authorize hardcoded dark brushes in light UI.

## Reference-to-control mapping

| Approved specimen | Existing implementation owner | Boundary |
| --- | --- | --- |
| Buttons and icon actions | `AppButton`, `IconButton` | Reuse semantic variants and sizes |
| Text, fields, and errors | `AppText`, `FormField`, `ValidationMessage`, `ActionInputField` | Hosts own values and validation decisions |
| Dropdowns and numeric inputs | Native `ComboBox`, `NumericUpDown`, shared styles | Preserve native input and popup behavior |
| Boolean settings | Native `ToggleSwitch`, shared styles | Use the Autosave appearance; do not change exclusive choices into switches |
| Slider and optional controls | `ValueSlider`; existing native Settings composition | One synchronized value, optional numeric input and clickable marks |
| Lists and status | Native list styles, existing sidebar rows | Retain domain status meanings and commands |
| Feedback and empty content | `InlineNotice`, `EmptyState`, `ValidationMessage` | Hosts choose severity and own messages |
| Dialogs and menus | `DialogService`, `DialogWindow`, `DialogBody`, `DialogActions`, native menus | Preserve focus, dismissal, and owner positioning |
| Graph elements | Existing editor controls | Share theme resources, not graph behavior |

When an optional behavior needs implementation, use the smallest composition that fits confirmed consumers. Do not copy HTML event handling into view code or invent control properties that the current API does not expose.

## Actions

Use `AppButton` for ordinary actions. `Icon` and `IconSize` add a glyph before the `Content` text, or show it alone when there is no content. Set both the semantic variant and size when the default does not express the action.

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

Variants are `Neutral`, `Primary`, `Secondary`, `Danger`, and `Ghost`. Sizes are `Compact`, `Standard`, and `Large`.

Use `Ghost` for unframed text actions. It stays transparent at rest and when disabled, with themed hover and pressed feedback. Use filled `Secondary` for ordinary secondary actions. The zoom strip uses `Neutral` for all five buttons, including the percentage.

Enabled filled graphite buttons share a subtle inset light top edge and dark bottom edge. Ghost and disabled buttons remain flat. The zoom housing has an inset light top edge. These edges add depth without gradients, outer shadows, or layout changes.

Use `IconButton` for unframed icon-only actions. `Icon` and `IconSize` select the glyph; `Label` supplies the tooltip and automation name. For filled icon actions, such as the zoom strip, use a compact `AppButton` containing an `AppIcon`, with a tooltip and automation name.

```xml
<controls:IconButton Label="Close" Command="{Binding CloseCommand}">
    <controls:AppIcon Width="10" Height="10" Icon="Close" />
</controls:IconButton>
```

Keep native `Button` for structural interaction such as a whole card or row. Caption buttons and editor zoom controls also keep their specialized behavior.

Home and window caption controls reuse `IconButton` with the `window-action` class. They have transparent fills and borders at rest and retain the shared window-action hover and pressed feedback. Caption controls also use `window-caption` and have 2px gaps.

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

Set `Command` to make the text a link: underlined, with an amber hover and focus color. Enter, Space, or a click runs it.

Keep native `TextBlock` inside a component when it must inherit state from a parent control. Editor node, port, group, coordinate, and badge text remains specialized.

## Exclusive choices

Use native `RadioButton` controls with `Classes="choice mode"` for side-by-side mode choices or `Classes="choice objective"` for objective rows. `GraphiteComponents.axaml` includes both shared treatments. Set a distinct `GroupName` per choice group, bind `IsChecked`, and supply an automation name.

Arrange an `AppIcon` and native text inside each choice. Use `choice-title` and `choice-description` on the text blocks for shared typography, wrapping, and selected-state colors. Mode choices place the radio indicator at the top right; objective rows place it at the left. The controls retain native radio behavior and the shared outer focus ring.

For a fixed goal, use a `Border` with `Classes="choice-summary"` containing existing icon and text components, not a disabled radio button. Its `choice-title` text receives shared semibold emphasis.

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

## Sliders

`ValueSlider` exposes `Label`, `Unit`, `Minimum`, `Maximum`, two-way `Value`, `DefaultValue`, `Marks`, `ShowNumeric`, `SnapToMarks`, and `ShowReset`, and `DisplayText`. Numeric input, mark snapping, and Reset default on; marks default empty. `DisplayText` replaces the numeric field with read-only text. With `SnapToMarks` off, marks are click shortcuts, the slider moves in whole steps, and typed values stay exact.

```xml
<controls:ValueSlider Label="Zoom" Unit="%"
                      Minimum="25" Maximum="200" DefaultValue="100"
                      Value="{Binding ZoomPercent}"
                      ShowNumeric="True" />
```

Set `Marks` to a collection of numeric presets when needed. Marks are clickable and keyboard-accessible. Dragging snaps to marks; typed values remain unsnapped within bounds. Fractional values display without integer rounding; numeric increment defaults to one. Reset restores `DefaultValue`. Changing optional controls preserves the value binding.

## Sections And Feedback

Use `SectionHeader` for a section title and optional action. The caller owns section content and navigation.

Set `Icon` for an optional shared `AppIcon` with an 8px title gap. `IsCompact="True"` uses a 13px heading; the default heading and `ActionContent` are unchanged. Workspace settings use `Factory` and `PlanSettings` icons with compact headings.

Workspace settings are compact label/value rows. Caption labels are muted, rename is an icon-only `IconButton` with the `Edit` icon, and Retarget, Check, and Edit use `Neutral` compact buttons. Update is `Primary`.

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

Use `InlineNotice` for callouts. `Severity` accepts `Information`, `Success`, `Warning`, or `Error` and defaults to `Warning`. A nonempty `Title` adds a heading and selects the expanded gallery presentation. Without a title, presentation is compact; `banner` spans a surface edge.

```xml
<controls:InlineNotice Message="This plan uses a different factory version." />
<controls:InlineNotice Severity="Error"
                       Title="Calculation failed"
                       Message="{Binding CalculationError}" />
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

The workspace uses one integrated sidebar for Plans, Trash, and Workspace settings. When collapsed, one compact `Neutral` button shows the active section title and reopens that section. It overlays the canvas at a 12px top-left inset, below any mismatch banner, without reserving sidebar width. The expanded footer holds three equal icon-over-label buttons (Plans, Trash with count, Settings). The collapsed button adds an amber count of unsaved plans and a dot when a definition update is available. Plans shows the factory name and version, an unsaved bar with Save All, and a filter and sort from eight plans. Rows state Unsaved, Draft, or Version differs in text. Workspace settings contains the Factory block with Retarget and the definition revision check or Update, and the selected plan's name and calculation settings. Row settings actions target their own plan without selecting it.

The context header shows the factory and current plan, without game/version metadata. File > Application settings opens application preferences, including Theme. `CanvasZoomStrip` sits horizontally at the editor's bottom-right; coordinate preferences remain independent.

`PlanSidebarRow` renders the player's chosen game icon through `RecipeItemIcon`. Its Change icon action opens `PlanIconPickerDialog`, with searchable item, recipe, and machine choices from `PlanIconPickerViewModel`. Each recipe appears once even when several machines support it, and machines without recipes remain available.

Plan icons store game/entity references, never asset paths. Saved-plan icon changes persist immediately without saving dirty graph edits. Draft choices persist on first save. Missing or foreign-game entities render the default fallback without replacing the stored reference. Cancel leaves the choice unchanged.

The collapsed sidebar reuses `AppButton` with `Size="Compact"`, the shared `CollapseSidebar` icon, and the active section title. Collapse and reopen preserve selection, the graph's position in the window, and zoom, and transfer keyboard focus between the two controls. Canvas-local pan compensates for the layout change and stays synchronized with the plan's saved viewport.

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
| `GameCard` | `GameCardViewModel` | Extractor catalog card with art or the game's initial, install status, Download and Guide |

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
Display an existing port `ValueLabel` string as is. Otherwise show the planned rate
through the port from the calculation, converted to the selected rate unit. Show
no rate before a calculation supplies one. Never save calculated rates into the model.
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
| Native `MenuItem` | Platform menu behavior |
| Structural card, row, caption, and toggle buttons | Their containing surface owns interaction and state |

Add a component only when it gives repeated behavior or presentation one clear owner. Do not extract layout solely to shorten a view.

## Review UI changes

Check the relevant specimens in `FactoryPlanner.GraphitePreview`. Run its headless coverage with `dotnet test FactoryPlanner.GraphitePreview.Tests/FactoryPlanner.GraphitePreview.Tests.csproj`; captures are written under the system temporary directory in `opencode/graphite-preview`. Exercise keyboard focus, switches, numeric edits, clickable slider marks, open dropdowns, menus, dialog dismissal, and reset behavior where applicable. Verify default, minimum-size, light, and dark rendering with the [headless visual tests](visual-regression-testing.md). Review intentional snapshot changes against `DESIGN.md`; existing baselines are not the design authority.
