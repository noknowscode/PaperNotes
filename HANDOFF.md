# HANDOFF — PaperNotes end-to-end build + multi-note stack + mobile editor
Updated: 2026-08-04

## Sixth pass (2026-08-04): sheet-metrics font — ruled aesthetic restored in mobile edit
User rejected the plain-text edit mode (rules vanishing while writing kills the app's conceit). Fix: `MartianMono-Sheet.ttf` — same face, vertical metrics patched with fonttools (`make-sheet-font.py` in session scratchpad; ascent 1750 / descent −250 at upm 1000, typo+hhea+win aligned, USE_TYPO_METRICS) so the **natural** line box is exactly the 28px ruled grid with the baseline low on the rule. The unified edit box uses it directly: rules stay visible while typing, glyphs+caret ride them natively, IME untouched, glyph positions identical across the edit↔read transition (screenshot-verified on Pixel 8, typing integrity confirmed clean). Inner ScrollViewer drives the rules layer while editing; commit takes focus (IsTabStop grid) so the keyboard stays down instead of falling into the TitleBox. Numbers still step back during edit (only rules persist) — revisit only if the user asks. Regenerate the font with the scratchpad script if metrics ever need retuning; keep the desktop page (34px box) OFF this font — desktop display uses BlockLineHeight and its own grid.

## Fifth pass (2026-08-04): unified mobile editing — THE mobile architecture
Per-row TextBox editing is **unworkable against the Android IME** — three verified failure modes: (1) soft keyboards never deliver Enter/backspace-at-0 as KeyDown; (2) a zero-width-sentinel + SelectionChanged guard scrambles IME batch commits (text landed reversed); (3) ANY per-keystroke managed read of TextBox.Text during composition races Uno's native↔managed sync and reorders rapid input. Decision (user-approved): mobile edits the sheet as ONE native multiline TextBox (`PaperEditor.UnifiedEditing`): tap sheet → rules/numbers lift, whole sheet becomes plain text, IME owns everything; commit on `InputPane.Hiding` (window-resize heuristics don't fire — Uno absorbs the keyboard via visible-bounds padding, verified) or LostFocus → parse lines → ruled display returns. Desktop keeps the per-row editor untouched. On-device verified: tap→edit, native Enter/newline, native backspace merge, keyboard-close commit back to ruled display. NOT yet verified on-device: typing integrity after removing the TextChanged live wiring (final fix deployed; needs 10 seconds of real thumbs — type a few words, close keyboard, confirm nothing scrambles). Autosave on mobile now lands at commit (pen-down), not per keystroke. Also this pass: audit (themed rule color, close-time save flush, Debouncer CTS race, hygiene), grid-drift fix (UseLayoutRounding=false — fractional DPI), red-serif `// comments` (fig. 00), keyboard avoidance via AdjustResize + focused-row scroll (desktop-verified logic; mobile moot under unified editing). Never run input automation against the phone while locked or during the user's workday — three lock-screen misfires and one Teams-notification collision this session.

## Second pass (2026-08-03)

## Fourth-pass additions (same day): Android on-device + mobile UX
Deployed to the Pixel 8 (`dotnet build -f net10.0-android -t:Run -p:AdbTarget="-s <serial>"`). Two transient build failures were **host memory pressure** (d8 `java.exe` exit 1, then MANIFESTMERGER "insufficient memory for the JRE") — free RAM and rebuild, nothing is wrong with the project. Comments (`// …`) now render in red Newsreader italic (fig. 00 annotations; `TokenKind.Comment`). Mobile got the sheet-control cluster + INDEX toggle (index renders as a sheet swapped over the editor — DrawerControl avoided deliberately) and tap-anywhere-resumes-last-caret (editor records row+caret on blur; falls back to last-line-end on untouched sheets; memory reset on SetLines). All verified on-device via `adb input tap/text` + `screencap` — no desktop focus stealing. Remaining mobile gap: keyboard avoidance for lines low on the sheet (untested); phone store is device-local (no sync).

## Third-pass additions (same day): caret alignment
The caret on Uno Skia TextBox is drawn from **natural font metrics** and ignores any LineHeight stamped on the internal text view — probes showed a 17px caret at the top of a 34px BlockLineHeight box (misaligned with glyphs), and stamping made it grow 17→34 on the first keystroke. Final scheme: edit mode runs on pure natural metrics (caret+glyphs always agree), the box is margin-dropped `lineBox − naturalLine` onto the rule, `LineRow.MinHeight = lineBox`, and the row holds its measured footprint during edit. Known v1 tradeoff: a wrapped row compresses to natural spacing while being edited, snapping back to the 34px grid on blur. Desktop title weight is now Medium. Do NOT reintroduce internal-TextBlock LineHeight stamping — the caret will never follow it.

## Second-pass additions (same day)
User-driven mid-session: 980×620 fixed page window (fig. 00 reference size) on a 34px ruled grid; multi-note stack (notes.json, legacy note.json migration) with swap/new/discard + slide-and-settle motion (200ms out / 350ms in, house curve); single header (killed the duplicate Paper2 strip) with quiet text controls ‹ n/m › NEW DISCARD + Ctrl+PageUp/PageDown/N/Delete; index rail with click-to-jump and live title refresh. Fixed the click-to-edit vertical jump: Uno's TextBox content view is created lazily and unmeasured — LineHeight is stamped from LayoutUpdated (scoped to the ContentElement ScrollViewer; the placeholder outside it gets LineHeight in the template). Runtime-verified: rail jump, NEW, DISCARD, swap-back persistence, edit-mode alignment. Tests 23/23. Everything below this section is the original first-pass record.

## Where we are
Implemented the full "Paper" spec (briefs live in `OneDrive - Uno Platform\Desktop\unOS\AI-builds\Napkin\`) from scratch: single-project Uno app (desktop/iOS/Android, Uno.Sdk 6.6.42, net10.0), paper theme + Martian Mono/Newsreader fonts with Skia weight manifests, JSON NoteStore with debounced autosave and corrupt→.bak recovery, PaperEditor (numbered LineRows, Enter-split/Backspace-merge, wrap on ruled grid), Skia rules layer + Perlin grain, fig.00 keyword-weight styling (display/edit swap per row), quiet entrance motion, fixed 340×460 widget window. Mid-session the user supplied the fig.00 reference render; polish pass matched it (heavy keywords, graphite punctuation, baseline-aligned 9px gutter numbers, 28px line box everywhere).

## Last verified state
- Build: desktop Debug+Release 0 warnings; android 0 warnings; ios compiles (2 warnings, codesign-class). Tests 22/22 pass.
- Runtime (desktop, screenshot-verified): weights render per manifest; typing/split/renumber/merge/wrap on rules; save→"saved"; relaunch→"restored"; corrupt note.json→note.bak + "new sheet", no crash; window 340×460 non-resizable (WS_THICKFRAME absent).
- Git: main, clean at `fix: drop removed InitializeLogging from mobile heads; fix widget dpi resize`.

## Next actions (in order)
1. Mobile runtime pass (plan step 13): Android emulator + iOS simulator — safe areas, keyboard avoidance of focused line (VisibleBoundsPadding is set; no explicit InputPane handling yet).
2. Screen-reader pass: names + LiveRegion are set; needs an audible Narrator check.
3. Reduced-motion runtime check (code-guarded via UISettings.AnimationsEnabled; not toggled live).
4. Investigate once: transient crash seen on immediate relaunch after Stop-Process (single occurrence, not reproduced).
5. Nice-to-have deferred: red caret (WinUI has no CaretBrush), cross-line selection (per-row TextBox limitation, accepted v1).

## Open questions
- Widget titlebar row currently coexists with OS chrome (plain-window v1 answer); revisit borderless+drag-rect if the duplicate chrome bothers.
- Spec weights 420/750 snapped to static 500/700 (Google Fonts static slices); accept or instance exact weights with fonttools.

## Relaunch
```
cd C:\Users\Platform006\PaperNotes
dotnet build PaperNotes\PaperNotes.csproj -f net10.0-desktop
# uno-app MCP: .mcp.json is in repo root — start the session in this folder so the DevServer connects; then uno_app_start
```
