# Paper — Design Brief (Uno Platform)

The visual system is inherited, not invented: fig. 00 of the CODE/FIGURE folio, already proven in the three HTML prototypes. This brief translates it to XAML resources.

## Visual direction

- Warm paper ground, ink typography, one red accent reserved for the "human hand" (save status).
- No hue-based syntax color: hierarchy is carried by **font weight, spacing, and tone** — like line weights in a technical drawing.
- Subtle fractal-noise grain over the whole surface (10% opacity, multiply) so the paper reads as material, not backdrop.
- Naoto Fukasawa-inspired restraint: the object should feel "without thought" — quiet motion, no ornament beyond the ruled paper itself.

## Theme resources (ResourceDictionary)

```xml
Color Paper     #F1F0EB
Color Paper2    #EBEAE2   (gutter / titlebar fill)
Color Ink       #1C1B16
Color Graphite  #77756A   (line numbers, secondary)
Color Faint     #D4D2C7   (rules, placeholders)
Color Red       #A8402F   (status text, caret)
FontFamily Mono   ms-appx:///Assets/Fonts/MartianMono-VF.ttf#Martian Mono
FontFamily Serif  ms-appx:///Assets/Fonts/Newsreader-Italic-VF.ttf#Newsreader
```

Light theme only in v1. (The folio has no dark mode; forcing one would break the paper conceit.)

## Layout structure

Shared `NotePage` composition, top to bottom:

1. **Eyebrow bar** — "PAPER · NOTE" left, save status right; 1 px ink rule underneath.
2. **Title input** — borderless TextBox, placeholder "untitled".
3. **PaperEditor** — 1 px ink border, fills remaining height; grain overlay spans the page.

Desktop widget variant adds a slim titlebar row (Paper2 fill, app name, status) above the eyebrow, per `notes-widget.html`; window fixed at 340×460.

## Typography

| Role            | Font          | Weight | Size    | Notes                          |
|-----------------|--------------|--------|---------|--------------------------------|
| Eyebrow         | Martian Mono | 420    | 10–11px | tracking +0.22em, uppercase    |
| Title (mobile)  | Martian Mono | 300    | ~30px   | large, light                   |
| Title (widget)  | Martian Mono | 420    | ~14px   | inline `const … = {` row style |
| Body lines      | Martian Mono | 400    | 14px    | fixed LineHeight (see below)   |
| Line numbers    | Martian Mono | 400    | 9–10px  | Graphite, tracking +0.1em      |
| Save status     | Newsreader   | 420 it | 15px    | Red; the only serif on screen  |

Weights require the variable-font manifest (Architecture Brief, Platform constraints).

## Spacing & the ruled grid

- **The line box is the design's unit:** mobile/desktop-page 28 logical px, widget 26 px.
- Rules are 1 px Faint lines drawn at every line-box boundary, for the full editor height (empty lines included) — drawn by the editor's Skia layer, not per-element borders.
- Text sits ON the rule: body text is laid out with fixed LineHeight equal to the line box, baseline-aligned so descenders cross the rule (verified against prototype renders).
- Number gutter: 3ch reserved left inset; numbers top-aligned to their line's first row.
- Wrapped text drops to the next ruled line (wrap rows are unnumbered — notebook behavior, prototype-confirmed).
- Page padding: mobile 22px horizontal; widget 12–14px; editor inner padding ~1rem.

## Component hierarchy

```
NotePage
 ├─ EyebrowBar        (Grid: TextBlock + StatusTextBlock)
 ├─ TitleBox          (restyled TextBox, no chrome, Faint underline, Red on focus)
 ├─ PaperEditor       (custom Control)
 │    ├─ ScrollViewer
 │    │    └─ LinesPanel (vertical)
 │    │         └─ LineRow ×N  (number TextBlock + borderless TextBox, rules drawn behind)
 │    └─ RulesLayer   (SKCanvasElement, fills viewport, scroll-synced)
 └─ GrainOverlay      (SKCanvasElement, IsHitTestVisible=False, topmost)
```

## Theme usage

- All colors/fonts via `{StaticResource}` from the one dictionary — no literals in views.
- Control restyles are minimal templates (TextBox stripped to its content presenter), not new controls, except `PaperEditor` which is genuinely custom.

## Responsive / adaptive behavior

- Mobile: editor stretches; title scales with a `clamp`-equivalent (VisualState on window width is unnecessary — single column, fixed type ramp per form factor).
- Desktop widget: fixed window ⇒ no adaptive states at all.
- One `NotePage` with a `FormFactor` visual state group (Mobile / Widget) toggling the titlebar row and title style — chosen at launch, not at runtime.

## Unresolved Questions

- Exact LineHeight per platform: 28px assumed from the web prototype; must be verified against Skia's Martian Mono metrics on-device (one measurement spike, then locked as a resource).
- Widget titlebar: decorative traffic lights from the prototype, or honest platform chrome? Assumed decorative only if the window is borderless (see Architecture unresolved).
