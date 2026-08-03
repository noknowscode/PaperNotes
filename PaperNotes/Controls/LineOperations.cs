namespace PaperNotes.Controls;

/// <summary>
/// Pure line-editing operations for the paper editor: split on Enter, merge on
/// Backspace-at-start / Delete-at-end. No UI types so they unit-test directly.
/// </summary>
public static class LineOperations
{
    public readonly record struct EditResult(
        IReadOnlyList<string> Lines, int FocusIndex, int CaretIndex);

    /// <summary>Enter at <paramref name="caretIndex"/>: text after the caret drops to a new line below.</summary>
    public static EditResult SplitLine(IReadOnlyList<string> lines, int lineIndex, int caretIndex)
    {
        var line = lines[lineIndex];
        caretIndex = Math.Clamp(caretIndex, 0, line.Length);

        var result = new List<string>(lines.Count + 1);
        result.AddRange(lines.Take(lineIndex));
        result.Add(line[..caretIndex]);
        result.Add(line[caretIndex..]);
        result.AddRange(lines.Skip(lineIndex + 1));

        return new EditResult(result, lineIndex + 1, 0);
    }

    /// <summary>Backspace at line start: the line joins the end of the previous one; caret lands at the join.</summary>
    public static EditResult MergeWithPrevious(IReadOnlyList<string> lines, int lineIndex)
    {
        if (lineIndex <= 0)
        {
            return new EditResult(lines, 0, 0);
        }

        var joinPoint = lines[lineIndex - 1].Length;
        var result = new List<string>(lines.Count - 1);
        result.AddRange(lines.Take(lineIndex - 1));
        result.Add(lines[lineIndex - 1] + lines[lineIndex]);
        result.AddRange(lines.Skip(lineIndex + 1));

        return new EditResult(result, lineIndex - 1, joinPoint);
    }

    /// <summary>Delete at line end: the next line joins this one; caret stays put.</summary>
    public static EditResult MergeWithNext(IReadOnlyList<string> lines, int lineIndex)
    {
        if (lineIndex >= lines.Count - 1)
        {
            return new EditResult(lines, lineIndex, lines[lineIndex].Length);
        }

        var caret = lines[lineIndex].Length;
        var result = new List<string>(lines.Count - 1);
        result.AddRange(lines.Take(lineIndex));
        result.Add(lines[lineIndex] + lines[lineIndex + 1]);
        result.AddRange(lines.Skip(lineIndex + 2));

        return new EditResult(result, lineIndex, caret);
    }
}
