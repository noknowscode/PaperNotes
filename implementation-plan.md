# Paper — Implementation Plan

Small, verifiable steps; build + run on `net10.0-desktop` after each; conventional commits.

## Implementation Plan

1. **Scaffold** — `dotnet new unoapp` (blank preset, no Extensions/MVUX), targets `desktop;ios;android`. Strip template noise.
   `feat: scaffold single-project app (desktop, ios, android)`
2. **Fonts** — add MartianMono-VF + Newsreader-Italic-VF with `.manifest` files; smoke page showing weights 300/400/750. *Gate: weights visibly differ on desktop.*
   `feat: add variable fonts with manifests`
3. **Theme resources** — colors + font resources dictionary from the Design Brief.
   `feat: add paper theme resources`
4. **Line-height spike** — measure Martian Mono 14px line box on Skia; lock `LineBoxHeight` resource (expected ≈28px). Closes Design unresolved #1.
   `chore: lock ruled line height from measured metrics`
5. **NoteStore + model** — record, JSON load/save, debounce helper; unit tests (round-trip, corrupt file → bak).
   `feat: add note store with debounced persistence`
6. **NotePage static layout** — eyebrow, title box, bordered editor area; VisualState FormFactor (Mobile/Widget).
   `feat: add note page layout`
7. **PaperEditor v1** — LineRow stack: borderless TextBox + number, Enter split / Backspace merge / renumber; pure-function helpers + tests.
   `feat: add paper editor with line split and merge`
8. **Rules layer** — SKCanvasElement drawing rules every LineBoxHeight, scroll-synced; text verified sitting on rules against prototype screenshots.
   `feat: draw ruled lines on skia layer`
9. **Wire state** — editor ↔ NoteViewModel ↔ store; status lifecycle words; restore on launch.
   `feat: wire note state and autosave`
10. **Grain** — SKCanvasElement overlay, PerlinNoiseFractalNoise shader, 10% multiply, cached tile.
    `feat: add paper grain overlay`
11. **Motion** — load-in + line-settle storyboards; reduced-motion bypass.
    `feat: add quiet entrance and line motion`
12. **Desktop widget window** — fixed 340×460 `OverlappedPresenter`, widget titlebar row.
    `feat: fix desktop window as widget`
13. **Mobile pass** — safe areas, keyboard avoidance, Android/iOS runs.
    `fix: mobile safe area and keyboard handling`
14. **Verification sweep** — the 9 runtime checks in the Interaction Brief, all three targets; a11y pass.
    `docs: record verification results`

Steps 1–5 are pure plumbing (no design risk); 7–8 carry the real risk and get the test budget.

## Unresolved Questions

Consolidated from the three briefs — answer before step 7, none block steps 1–6:

- **Widget chrome:** plain fixed window (recommended v1) vs borderless always-on-top with decorative traffic lights. Borderless adds drag-rectangle + titlebar API work.
- **Mobile frame:** paper UI edge-to-edge (recommended, assumed) vs prototype's decorative phone-status styling.
- **Newsreader:** keep for status word (recommended — it's the design's one human mark) vs drop the asset.
- **Cross-line selection:** accept per-row limitation v1 (recommended, matches prototype) vs single-TextBox rearchitecture.
- **Up/Down column memory:** best-effort v1 or defer.
