namespace PaperNotes.Models;

public sealed record Note(string Title, IReadOnlyList<string> Lines)
{
    public static Note Empty { get; } = new(string.Empty, [string.Empty]);
}
