# Paper — Interaction Brief (Uno Platform)

## User flows

There is exactly one flow, in two entry moods:

1. **First run:** launch → empty sheet, status "new sheet" → tap/click body → type → status "editing…" → 400 ms idle → "saved".
2. **Return:** launch → note restored, status "restored" → edit as above.

Title and body are independently editable; both feed the same debounced save.

## Input behavior

- **Typing** on a line edits that line in place; text wraps at the editor edge onto the next ruled line (unnumbered continuation rows).
- **Enter** splits the current line at the caret → new numbered line below, caret at its start; numbers below re-sequence.
- **Backspace at line start** merges the line into the previous one; caret lands at the join point.
- **Delete at line end** merges the next line up (desktop keyboards).
- **Up/Down at row boundaries** moves focus across LineRows preserving horizontal caret position (best-effort column memory).
- **Tab** (desktop) inserts two spaces — stays in the editor, code-editor feel. Mobile keyboards: no tab handling.
- **Tap/click below the last line** focuses the last line, caret at end (paper: you write on the next free rule).
- Title field: single line, Enter moves focus to line 1.

## Empty states

- Empty body: line 1 exists, empty, showing the full-height ruled sheet — an empty page is still ruled paper. Placeholder (Faint) on line 1 only: "start typing…".
- Empty title: placeholder "untitled".

## Loading states

- Load is a local file read — near-instant. No spinner: page renders empty-sheet immediately; restored content appears within the load-in animation window, so restore is perceived as part of the entrance.

## Error states

- Save failure (disk/permission): status shows "couldn't save" in Red; retry on next debounce tick. Content is never discarded in-session.
- Corrupt/unreadable `note.json`: treat as first run; move bad file aside (`note.bak`) rather than deleting.
- No dialogs anywhere. The status line is the only messenger.

## Animations / transitions (Fukasawa register)

- **Page load-in:** whole content translates up 8 px + fades in, 850 ms, decelerating cubic (matches web `cubic-bezier(.22,.61,.36,1)`). Storyboard on page `Loaded`.
- **New line settle:** an inserted LineRow fades in from 3 px below, 500 ms, same easing.
- **Status change:** plain text swap — no animation; the words are quiet on purpose.
- Nothing bounces, nothing scales. Motion says "the object was already there."
- **Reduced motion:** skip both storyboards when animations are disabled system-wide (`UISettings.AnimationsEnabled` equivalent per target); state changes apply instantly.
  Evidence: https://platform.uno/docs/articles/features/working-with-animations.html

## Feedback states

- Caret: Red (`CaretBrush`-equivalent styling on the line TextBox) — the live "human hand" mark.
- Focus: Title underline Faint → Red. LineRows show no focus chrome; the caret is the focus indicator.
- Save lifecycle words: `new sheet → editing… → saved` / `restored` — always visible, top-right, Newsreader italic Red.
- No pressed/hover effects on the sheet; it is paper, not buttons.

## Accessibility

- `AutomationProperties.Name` on title ("Note title") and editor ("Note, line N of M" per row).
- Full keyboard operability on desktop (all caret/merge/split behavior above).
- Status changes announced via LiveRegion (polite) so screen readers hear "saved".
- Contrast: Ink on Paper ≈ 12:1; Graphite numbers ≈ 4.6:1 (fine for non-essential); Red status ≈ 5+:1. Grain at 10% must not push body contrast below 4.5:1 — verify in runtime checks.
- Touch targets: full-width line rows, ≥ 40 px effective height with padding.

## Runtime verification steps

1. Desktop: type past the right edge → text drops to next ruled line; rule under every visual row; number stays on first row.
2. Enter mid-line → line splits; numbers re-sequence; new row settles in (and does NOT animate when system animations are off).
3. Backspace at line start → merge; caret at join.
4. Kill app, relaunch → title + lines restored, status "restored".
5. Corrupt `note.json` by hand, relaunch → empty sheet, `note.bak` created, no crash.
6. Widget: window is 340×460, not resizable; layout matches `notes-widget.html` side-by-side.
7. Android/iOS: focus last line with keyboard open → focused line remains visible above the keyboard.
8. Screen reader pass: title, lines, and a save announce.
9. Weight check: title renders light (300), body regular (400) — proves the variable-font manifest works on each target.

## Unresolved Questions

- Column-memory for Up/Down across lines: nice-to-have; ship v1 with caret-to-start/end if it fights the per-row TextBox model?
- Mobile selection across lines (per-row TextBoxes can't share a selection): acceptable v1 limitation, or does it demand a single-TextBox architecture? Assumed acceptable — the prototype has the same per-div behavior.
