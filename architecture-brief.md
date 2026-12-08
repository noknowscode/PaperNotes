# Paper — Architecture Brief (Uno Platform)

Rebuild of the fig. 00 "paper code editor" note app as a single Uno Platform codebase producing:

- **Mobile app** (iOS / Android) — one screen, one function: a single note.
- **Desktop widget** (Windows / macOS / Linux via Skia Desktop) — same screen in a small fixed window.

## App / module structure

```
PaperNotes/                        (single project, Uno.Sdk)
  App.xaml / App.xaml.cs           startup, window sizing per platform
  Presentation/
    NotePage.xaml(.cs)             the one page (shared by all targets)
    NoteViewModel.cs               title + lines + save status
  Controls/
    PaperEditor.cs                 custom control: numbered ruled editor
    PaperEditor.Line.cs            per-line row logic (split/merge/caret)
    GrainOverlay.cs                SKCanvasElement noise layer
  Services/
    INoteStore.cs / NoteStore.cs   load/save JSON, debounce
  Models/
    Note.cs                        record: Title, IReadOnlyList<string> Lines
  Assets/Fonts/                    MartianMono-VF.ttf (+ .manifest), Newsreader-Italic-VF.ttf (+ .manifest)
  Platforms/                       heads only; no platform code expected beyond defaults
```

- Single project, single renderer: Uno 6 Skia rendering across desktop and mobile, so the custom-drawn pieces (rules, grain) behave identically everywhere.
  Evidence: https://platform.uno/docs/articles/features/using-skia-desktop.html
- Target frameworks: `net10.0-desktop`, `net10.0-ios`, `net10.0-android`. No WASM in v1 (widget + mobile were the ask).

**Decision:** plain MVVM (one `NoteViewModel`, `INotifyPropertyChanged`) — no MVUX, no Uno.Extensions host.
**Reason:** one screen, one model, one service; the editor is control-centric (caret, split/merge are imperative by nature). MVUX's feeds/codegen buy nothing here.
**Tradeoff:** if the app grows to multiple notes/lists, revisit MVUX for the note-list feed; the `INoteStore` seam keeps that door open.

## State model

- `Note` — immutable record `{ string Title, IReadOnlyList<string> Lines }`.
- `NoteViewModel` — `Title`, `Lines` (ObservableCollection mirrored from the editor), `SaveStatus` (`New | Editing | Saved | Restored`).
- `PaperEditor` owns transient editing state (focused line, caret index); commits line text changes to the VM on change.
- Save pipeline: any VM change → 400 ms debounce → `INoteStore.SaveAsync(note)` → `SaveStatus = Saved`.

## Navigation model

None. One page, set as window content in `OnLaunched`. No frame, no navigation service.

## Services / dependencies

- `INoteStore` — the only service. JSON file in `ApplicationData.Current.LocalFolder` (`note.json`).
  **Decision:** file in LocalFolder, not `LocalSettings`.
  **Reason:** settings values have small size limits; note bodies are unbounded text.
  **Tradeoff:** slightly more code (file IO + serialization) than a settings key.
  Evidence: https://platform.uno/docs/articles/features/applicationdata.html
- SkiaSharp (`SKCanvasElement`) — rules + grain drawing. Already the render stack; no extra native dependency.
  Evidence: https://platform.uno/docs/articles/controls/SKCanvasElement.html
- No DI container. Two constructor-injected classes; `App` composes them.

## Data flow

```
keystroke → PaperEditor line row → LineChanged → NoteViewModel.Lines
         → debounce(400ms) → NoteStore.SaveAsync → SaveStatus "saved"
launch   → NoteStore.LoadAsync → NoteViewModel → PaperEditor renders lines → SaveStatus "restored"
```

One direction in, one direction out. The editor never reads the store; the store never touches the UI thread beyond the status property.

## Platform constraints

- **Fonts:** Martian Mono and Newsreader are variable fonts. On Skia/iOS a `.manifest` beside the `.ttf` maps FontWeights to instances — required for the weight-as-token typography (300 title, 400 body, 750 keyword).
  Evidence: https://platform.uno/docs/articles/features/custom-fonts.html (Variable fonts and font manifest)
- **Desktop widget:** fixed 340×460 logical px window; `OverlappedPresenter` in `OnLaunched` with `IsResizable = false` (desktop target only, `#if HAS_UNO_SKIA`/platform check).
  Evidence: https://platform.uno/docs/articles/features/windows-ui-xaml-window.html (Fixing a window size)
- **Mobile:** full-screen page; safe-area via `VisibleBoundsPadding`. Software keyboard must not cover the focused line (ScrollViewer + `InputPane` handling on Android/iOS).
- **Grain:** `SKShader.CreatePerlinNoiseFractalNoise` ≈ the web `feTurbulence` — same primitive, same look, drawn once and cached as a tiled bitmap.

## Testing / validation approach

- Unit: `NoteStore` round-trip (save → load → equal), debounce timing, legacy/corrupt JSON tolerance.
- Unit: line ops as pure functions (`SplitLine`, `MergeWithPrevious`, caret math) — extracted static helpers, no UI needed.
- Runtime: launch on `net10.0-desktop` first (fastest loop), verify with the Interaction Brief's runtime checklist; then Android emulator + iOS simulator passes.
- Visual: side-by-side against the HTML prototypes (`notes-widget.html`, `notes-mobile.html`) as the reference renders.

## Unresolved Questions

- Windows widget behavior: plain small window (v1) or true always-on-top/borderless? Borderless needs title-bar customization + drag rectangles — extra scope.
- iOS/Android: does v1 mobile need the phone *frame* aesthetics from the prototype (status bar tint), or just the paper UI edge-to-edge? Assumed edge-to-edge paper.
- Newsreader italic is only used for the save status word — worth the font asset, or use Martian Mono graphite? Assumed: keep it (it's the "human hand" of the design).
