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
    public async Task SaveThenLoad_RoundTripsNotesAndCurrentIndex()
    {
        var notebook = new Notebook(
            [new Note("groceries", ["milk", "eggs", ""]), new Note("ideas", ["terrain gen"])],
            CurrentIndex: 1);

        await Store.SaveAsync(notebook);
        var loaded = await Store.LoadAsync();

        Assert.NotNull(loaded);
        Assert.Equal(2, loaded.Notes.Count);
        Assert.Equal(1, loaded.CurrentIndex);
        Assert.Equal("ideas", loaded.Current.Title);
        Assert.Equal(["milk", "eggs", ""], loaded.Notes[0].Lines);
    }

    [Fact]
    public async Task Save_Overwrites_PreviousNotebook()
    {
        await Store.SaveAsync(new Notebook([new Note("v1", ["a"])], 0));
        await Store.SaveAsync(new Notebook([new Note("v2", ["b"]), new Note("v3", ["c"])], 0));

        var loaded = await Store.LoadAsync();

        Assert.Equal(2, loaded!.Notes.Count);
        Assert.Equal("v2", loaded.Current.Title);
    }

    [Fact]
    public async Task Load_LegacySingleNote_MigratesToOneSheetNotebook()
    {
        Directory.CreateDirectory(_dir);
        await File.WriteAllTextAsync(
            Path.Combine(_dir, "note.json"),
            """{ "title": "old sheet", "lines": ["a", "b"] }""");

        var loaded = await Store.LoadAsync();

        Assert.NotNull(loaded);
        Assert.Single(loaded.Notes);
        Assert.Equal("old sheet", loaded.Current.Title);
        Assert.Equal(["a", "b"], loaded.Current.Lines);
        Assert.False(File.Exists(Path.Combine(_dir, "note.json")), "legacy file should be consumed");
        Assert.True(File.Exists(Path.Combine(_dir, "notes.json")), "migrated notebook should be persisted");
    }

    [Fact]
    public async Task Load_CorruptNotebook_ReturnsNullAndMovesFileAside()
    {
        Directory.CreateDirectory(_dir);
        var path = Path.Combine(_dir, "notes.json");
        await File.WriteAllTextAsync(path, "{ not json ]");

        var loaded = await Store.LoadAsync();

        Assert.Null(loaded);
        Assert.False(File.Exists(path));
        Assert.True(File.Exists(Path.Combine(_dir, "note.bak")));
    }

    [Fact]
    public async Task Load_ValidJsonMissingNotes_TreatedAsCorrupt()
    {
        Directory.CreateDirectory(_dir);
        await File.WriteAllTextAsync(Path.Combine(_dir, "notes.json"), """{ "current": 3 }""");

        Assert.Null(await Store.LoadAsync());
        Assert.True(File.Exists(Path.Combine(_dir, "note.bak")));
    }

    [Fact]
    public async Task Load_OutOfRangeCurrentIndex_Clamps()
    {
        Directory.CreateDirectory(_dir);
        await File.WriteAllTextAsync(
            Path.Combine(_dir, "notes.json"),
            """{ "current": 99, "notes": [ { "title": "only", "lines": ["x"] } ] }""");

        var loaded = await Store.LoadAsync();

        Assert.Equal(0, loaded!.CurrentIndex);
    }

    public void Dispose()
    {
        try { Directory.Delete(_dir, recursive: true); } catch (IOException) { }
    }
}
