using PaperNotes.Models;
using PaperNotes.Services;

namespace PaperNotes.Tests;

public sealed class NoteStoreTests : IDisposable
{
    private readonly string _dir = Path.Combine(
        Path.GetTempPath(), "PaperNotesTests", Guid.NewGuid().ToString("N"));

    private NoteStore Store => new(_dir);

    [Fact]
    public async Task Load_FirstRun_ReturnsNull()
    {
        Assert.Null(await Store.LoadAsync());
    }

    [Fact]
    public async Task SaveThenLoad_RoundTripsTitleAndLines()
    {
        var note = new Note("groceries", ["milk", "eggs", ""]);

        await Store.SaveAsync(note);
        var loaded = await Store.LoadAsync();

        Assert.NotNull(loaded);
        Assert.Equal(note.Title, loaded.Title);
        Assert.Equal(note.Lines, loaded.Lines);
    }

    [Fact]
    public async Task Save_Overwrites_PreviousNote()
    {
        await Store.SaveAsync(new Note("v1", ["a"]));
        await Store.SaveAsync(new Note("v2", ["b", "c"]));

        var loaded = await Store.LoadAsync();

        Assert.Equal("v2", loaded!.Title);
        Assert.Equal(["b", "c"], loaded.Lines);
    }

    [Fact]
    public async Task Load_CorruptJson_ReturnsNullAndMovesFileAside()
    {
        Directory.CreateDirectory(_dir);
        var notePath = Path.Combine(_dir, "note.json");
        await File.WriteAllTextAsync(notePath, "{ not json ]");

        var loaded = await Store.LoadAsync();

        Assert.Null(loaded);
        Assert.False(File.Exists(notePath));
        Assert.True(File.Exists(Path.Combine(_dir, "note.bak")));
        Assert.Equal("{ not json ]", await File.ReadAllTextAsync(Path.Combine(_dir, "note.bak")));
    }

    [Fact]
    public async Task Load_ValidJsonMissingLines_TreatedAsCorrupt()
    {
        Directory.CreateDirectory(_dir);
        await File.WriteAllTextAsync(Path.Combine(_dir, "note.json"), """{ "title": "x" }""");

        Assert.Null(await Store.LoadAsync());
        Assert.True(File.Exists(Path.Combine(_dir, "note.bak")));
    }

    [Fact]
    public async Task Load_LegacyExtraProperties_Tolerated()
    {
        Directory.CreateDirectory(_dir);
        await File.WriteAllTextAsync(
            Path.Combine(_dir, "note.json"),
            """{ "title": "old", "lines": ["a"], "version": 99, "unknown": {} }""");

        var loaded = await Store.LoadAsync();

        Assert.Equal("old", loaded!.Title);
        Assert.Equal(["a"], loaded.Lines);
    }

    public void Dispose()
    {
        try { Directory.Delete(_dir, recursive: true); } catch (IOException) { }
    }
}
