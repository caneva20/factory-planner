# UI Component Guide

Use the controls in `FactoryPlanner.UI.Controls` for application UI. Add this namespace to AXAML files:

```xml
xmlns:controls="clr-namespace:FactoryPlanner.UI.Controls"
```

Prefer component properties over local style classes, brushes, font settings, and icon geometry.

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

Use `InlineNotice` for warning or error callouts. The default is compact; `banner` spans a surface edge.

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
Display existing port `ValueLabel` strings without calculating replacement rates.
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
