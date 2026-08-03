namespace PaperNotes.Models;

/// <summary>The stack of sheets: all notes plus which one is on top.</summary>
public sealed record Notebook(IReadOnlyList<Note> Notes, int CurrentIndex)
{
    public static Notebook Empty { get; } = new([Note.Empty], 0);

    public Note Current => Notes[Math.Clamp(CurrentIndex, 0, Notes.Count - 1)];
}
