# Rapture UI redesign brief

Redesign the Rapture desktop UI (Avalonia 12, `src/Rapture.Desktop`) to match the
reference mockup `Rapture mockup.html` (repo root). Use the HTML only as a visual and
behavioural spec. Do not embed HTML or web fonts.

## Hard rules

- **Keep ALL existing functionality and settings.** Nothing may be lost or hidden. The
  mockup is adjusted to the app, not the other way round (see "Preserve these features").
- Do not modify `Rapture.Core`, `Rapture.Hid` or `Rapture.Cli`. Desktop view models may be
  extended, with tests for new behaviour.
- Keep the existing public view-model members and commands so existing tests keep passing:
  `ApplyCommand`, `ApplyPerformanceCommand`, `RefreshCommand`, `ChoosePresetCommand`,
  `HexColor`, `SelectedColor`, `SelectedLightingMode`, `SelectedLightingDirection`,
  `Brightness`, `Speed`, `DpiStages`, `PollingRates`, `SelectedPollingRate`, `Status`,
  `HasError`, `IsBusy`.
- Follow `AGENTS.md`: one type per file; private fields and properties in camelCase with
  no leading underscore; never `var`; `this.x = x;` in constructors; CommunityToolkit.Mvvm
  `[ObservableProperty]`, `[RelayCommand]` (also for async), `[NotifyPropertyChangedFor]`,
  `[NotifyCanExecuteChangedFor]`; braces on every `if`/`else`/loop body.
- Wire every control to real logic. Where the mockup shows something the app cannot do,
  leave a clearly marked `TODO` and do not fake data: no hard-coded battery percentage, no
  fake "Applied" message, no DPI above what the device supports.
- **Never write to the mouse except on an explicit Apply action.** Switching profile,
  switching device, changing the theme, Reset and the initial state send nothing.

## Step 0: plan first (no code changes)

Read `MainWindow.axaml`, `MainWindowViewModel.cs`, `ViewModels/*`,
`Rapture.Core/CobraLightingSettings.cs`, `CobraDpiProtocol.cs`,
`CobraPollingRateProtocol.cs`, `CobraDeviceInfo.cs`, `docs/application.md` and `AGENTS.md`.
Write a short plan: files to add or change, the style and resource architecture, the mapping
of each mockup control to view-model members, new view-model members, and the phases below.
Then stop and wait for approval.

## Preserve these features (derived from the code)

1. **Device picker** over all discovered devices (FA60 and FA61), with a placeholder when
   empty, disabled while busy. Show the name and the VID:PID separately (add view-model
   display properties; do not change `CobraDeviceInfo`).
2. **Device description** text: either "Lighting control available" or the "still needs a
   lighting capture" text. Bind it; do not hard-code the positive text.
3. **Battery:** percentage with a level-based icon, plus the waiting, asleep, stopped and
   unavailable texts (`BatteryDescription`, `BatteryStatus`, `IsMouseAwake`).
4. **Refresh devices:** icon button with tooltip and accessible name, disabled while busy.
5. **Profiles 1-5** (all five), disabled while busy. Per-profile session state stays as today.
6. **All 7 lighting modes:** Off, Static, Breathing, Neon, Cycle breathing, Wave, Marquee
   mixed color, in a segmented grid of two rows (4 + 3).
7. **Direction 0/1** for every mode, as a two-option segment under the mode grid, with the
   existing "not yet verified" note.
8. **Colour** enabled only for modes that support it (Static, Breathing). Other modes show
   the mode's `LightingDescription` (for example "The effect chooses its own colors") in
   place of the picker.
9. **Brightness:** device levels 1-8, so the value stays 1-8 (tick-marked slider). Enabled for
   Static only. For Off and all animated modes show the existing `BrightnessDescription`
   ("Fixed at maximum for this effect" / "Off").
10. **Speed 1-8** with Slow/Fast labels for Breathing, Neon, Cycle breathing, Wave and
    Marquee. Hidden for Static and Off.
11. **Presets:** the 9 mockup swatches (Amber #FFB400, Orange #FF6A00, Red #FF3B3B,
    Pink #FF4FD8, Violet #8B5CF6, Blue #3B82F6, Cyan #22D3EE, Lime #9BE15D,
    White #FFFFFF) plus Yellow #FFFF00, a colour verified by USB capture. 10 swatches in two
    rows of 5. The HEX field is editable and validated with `RgbColor.TryParse`. Alpha stays
    disabled.
12. **DPI:** 5 stages, real range 100-10000, 100-DPI steps up to 5000 and 200-DPI steps above
    (reuse `DpiStageViewModel.Ticks` and snap to them). The slider edits the selected stage.
    Label the selection "Editing", not "active". Show a small marker on stages with unsent
    edits (`HasEdits`). When `DpiStages` is empty (device without DPI support) show an
    unsupported message instead of empty cards.
13. **Polling rate:** 125 / 250 / 500 / 1000 Hz from `CobraPollingRateProtocol.Rates`,
    starting with NO selection (as today), disabled when `!CanEditPerformance`.
14. **Status and error line** (`Status`, `HasError` styling), the busy indicator, and the
    Linux permission hint text.
15. **Disclaimer** that settings are not read back from the mouse.
16. **Open source badge** links to `https://github.com/jurajsokol/rapture_cobra_mouse`.

## Apply, Reset and change tracking

- **Dirty tracking per section.**
  - Lighting is one complete report. If any lighting field (mode, colour, brightness, speed,
    direction) changed since it was last applied for that device and profile, the next Apply
    sends the whole lighting report.
  - Performance keeps today's behaviour: only changed DPI stages and/or a changed polling
    rate are sent (`HasDpiEdits`, polling differs from last applied).
  - After a successful send, the sent fields are marked clean.
- **Primary footer button** "Apply to <profile name>" runs a new `ApplyAllCommand` that:
  1. runs `ApplyCommand` only if lighting is dirty;
  2. runs `ApplyPerformanceCommand` only if performance is dirty (check its `CanExecute`);
  3. stops after the first failure and reports which part failed in `Status`/`HasError`.
  It shows how many changes it will send (for example "Apply 2 changes to Profile 3"). It is
  **disabled with the label "No changes"** when nothing is dirty or while busy. Wire this
  with `[NotifyCanExecuteChangedFor]`.
- **Force re-send menu** (small split-button menu next to Apply): "Send all lighting" and
  "Send all performance". These send the full current values even if unchanged (for example
  after reconnecting the mouse). Keep `ApplyCommand` and `ApplyPerformanceCommand`
  unchanged as the building blocks.
- **Reset** restores the current profile's editor to its last applied values, or to the sample
  defaults if nothing was applied yet. It sends nothing. Enabled only when dirty.
- Add unit tests for dirty tracking, `ApplyAllCommand` ordering and failure handling, Reset,
  and for "switching profile/device/theme sends nothing".

## Layout (from the mockup)

- **Top bar:** logo ring and wordmark, device picker (name and ID), battery with icon, device
  status text, Profile picker, theme toggle (sun/moon), Refresh icon button, Open source badge.
- **Body** in a ScrollViewer: two columns (Live preview left, Lighting right), then a
  full-width Performance card. Collapse to one column below about 1000 px width. Set sensible
  default and minimum window sizes; nothing may be clipped at the minimum.
- **Bottom action bar** outside the ScrollViewer, pinned to the window bottom: info note,
  status/error line and busy indicator, Reset, Apply with the force re-send menu.
- The preview is shorter than in the mockup so lighting and performance fit a normal window.

## Live preview

- Draw the mouse from the mockup's SVG paths (shell, RGB strip, button regions) using
  `Path.Data`, gradient brushes and `Clip`, inside a `Viewbox` with a fixed design coordinate
  space. The mouse body stays black in both themes.
- The RGB strip and back ring take the selected colour. Off shows the mouse unlit. Multicolour
  modes show an illustrative multicolour treatment, not the picked colour.
- The **scroll wheel is a DPI-stage indicator** (`docs/application.md`), not a lighting
  element: render it neutral with a `TODO` instead of the lighting colour.
- Soft radial glow behind the mouse. Animated modes pulse, and the pulse speeds up with
  `Speed`. State in a comment that this is illustrative, not device timing.
- Summary text from the view model, for example "Breathing · #FFB400 · speed 2/8" or
  "Static · #FFB400 · brightness 8/8".
- Seven button hit areas: left, right, front side, rear side, wheel button, upper and lower
  under the wheel. Use a `Transparent` fill (not null) so hit-testing works, keep the SVG
  z-order so the under-wheel and wheel regions win over left/right, make them
  keyboard-focusable, and highlight on hover/focus with accent at 30% opacity plus an accent
  outline.
- The pill above the mouse shows the hovered or focused button name, otherwise "Button
  mapping is not supported yet". Expose a `ButtonRegionSelectedCommand` `[RelayCommand]` with
  a `TODO`. Do not build a fake configuration UI.

## Themes and reusable styles (required architecture)

All colours and sizes come from resources: **no hex literals in views.** Use
`ResourceDictionary.ThemeDictionaries` (`Dark` / `Light`) with
`Application.RequestedThemeVariant`. Override the FluentTheme accent and control brushes so
built-in controls match the palette.

File layout under `src/Rapture.Desktop`:

```
Themes/Colors.Dark.axaml     Color tokens, dark
Themes/Colors.Light.axaml    Color tokens, light
Themes/Brushes.axaml         SolidColorBrush keys (DynamicResource to the color tokens)
Themes/Tokens.axaml          CornerRadius, Thickness, spacing, sizes, font families and sizes
Styles/Typography.axaml
Styles/Buttons.axaml         primary, secondary, icon, split-button
Styles/SegmentedControl.axaml
Styles/Cards.axaml
Styles/Sliders.axaml
Styles/Inputs.axaml          TextBox (hex), ComboBox (toolbar)
Styles/Swatches.axaml
Styles/Pills.axaml           pill, badge
Styles/DpiStage.axaml
Styles/ColorPicker.axaml
Styles/Focus.axaml           global :focus-visible ring
Styles/AppStyles.axaml       merges all of the above; App.axaml includes it after FluentTheme
```

- Naming: `{Category}.{Role}[.{State}]`, for example `Brush.Text.Muted`, `Radius.Card`,
  `Space.Card`, `Size.ControlHeight`.
- Use `ControlTheme` for reusable control looks (`SegmentButton` as a RadioButton theme,
  `SwatchButton`, `IconButton`, `PrimaryButton`, `StageCard`) and style classes for variants.
  Segmented buttons, swatches and stage cards use radio semantics (RadioButton or ListBox),
  not plain buttons.
- Every control look must be adjustable from one place (tokens), so tweaking a radius, height
  or colour never needs a change in a view.
- Selected and checked states must not rely on fill alone. Use an accent border or indicator
  so non-text contrast is at least 3:1. Interactive control outlines also need at least 3:1.
  Add a dark outer ring on the colour picker knobs, and make the swatch ring dark enough in
  the light theme that the white swatch is visible.
- Visible focus ring (2 px accent) on every interactive control.
- Converters, one class per file under `Converters/`: speed to pulse duration, battery level
  to icon.

Palette (Dark / Light):

| Role | Dark | Light |
|---|---|---|
| Background | #0C0C0E | #F3F5F9 |
| Panel | #141416 | #FFFFFF |
| Control | #1A1A1D | #F3F5F9 |
| Border | #232327 | #E3E7EE |
| Border strong | #2E2E33 | #D5DBE5 |
| Segment selected | #2A2A2F | #FFFFFF (with a subtle shadow) |
| Text | #ECECEE | #141A26 |
| Muted text | #9A9AA3 | #5B6577 |
| Accent | #FF8A2B | #3F7A12 |
| Text on accent | #0C0C0E | #FFFFFF |
| DPI selected tint | #2A1A0D | #EEF7E4 |

Also define: accent hover and pressed, accent at 30%, badge, icon, swatch ring, error, warning,
success and focus ring colours, plus the theme-independent mouse body gradient and seam.

**Theme persistence:** a small settings service in `Rapture.Desktop` stores the theme in
`Environment.SpecialFolder.ApplicationData/Rapture/settings.json`. Default is Dark. Loading
and saving the theme sends nothing to the device.

**Typography:** Inter is already bundled (`WithInterFont()`) for body text. Bundle Space
Grotesk TTFs as `AvaloniaResource` together with its OFL licence text, for headings and
numbers. No Google Fonts link or network font loading.

**Sizes:** card radius 16, control radius 10-12, card padding 24, gaps 20. Buttons and segments
at least 44 px tall. Swatches at least 36 px with a 44 px hit area. Slider thumbs at least 20 px.

## Phases

Run `dotnet build src/Rapture.slnx` and `dotnet test src/Rapture.slnx` after each phase. Commit
only if asked.

1. Resource, theme and style infrastructure, theme toggle and persistence. Restyle the existing
   controls with no layout change.
2. Top bar and bottom bar: status line, Apply with dirty tracking and `ApplyAllCommand`, force
   re-send menu, Reset.
3. Lighting card: mode grid, direction, colour picker, brightness, speed.
4. Performance card: stage cards, tick-snapped slider, polling segments.
5. Live preview and button regions.
6. Empty, error, busy and unsupported states; resize and minimum-size behaviour; keyboard and
   focus pass. Update `docs/application.md` and `README.md` (the "Apply lighting" and "Apply
   performance settings" button names change).

## Finish

Build, run the app, and compare each section with the mockup in both themes. List everything
not matched, not wired, or left as a TODO.
