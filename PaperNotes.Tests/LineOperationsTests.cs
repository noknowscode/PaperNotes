using PaperNotes.Controls;

namespace PaperNotes.Tests;

public sealed class LineOperationsTests
{
    [Fact]
    public void SplitLine_MidLine_MovesTailToNewLine()
    {
        var result = LineOperations.SplitLine(["hello world", "next"], 0, 5);

        Assert.Equal(["hello", " world", "next"], result.Lines);
        Assert.Equal(1, result.FocusIndex);
        Assert.Equal(0, result.CaretIndex);
    }

    [Fact]
    public void SplitLine_AtStart_LeavesEmptyLineAbove()
    {
        var result = LineOperations.SplitLine(["abc"], 0, 0);

        Assert.Equal(["", "abc"], result.Lines);
        Assert.Equal(1, result.FocusIndex);
    }

    [Fact]
    public void SplitLine_AtEnd_CreatesEmptyLineBelow()
    {
        var result = LineOperations.SplitLine(["abc"], 0, 3);

        Assert.Equal(["abc", ""], result.Lines);
        Assert.Equal(1, result.FocusIndex);
        Assert.Equal(0, result.CaretIndex);
    }

    [Fact]
    public void SplitLine_CaretBeyondLength_ClampsToEnd()
    {
        var result = LineOperations.SplitLine(["ab"], 0, 99);

        Assert.Equal(["ab", ""], result.Lines);
    }

    [Fact]
    public void MergeWithPrevious_JoinsAndPlacesCaretAtJoin()
    {
        var result = LineOperations.MergeWithPrevious(["hello", " world", "z"], 1);

        Assert.Equal(["hello world", "z"], result.Lines);
        Assert.Equal(0, result.FocusIndex);
        Assert.Equal(5, result.CaretIndex);
    }

    [Fact]
    public void MergeWithPrevious_OnFirstLine_IsNoOp()
    {
        var result = LineOperations.MergeWithPrevious(["only", "two"], 0);

        Assert.Equal(["only", "two"], result.Lines);
        Assert.Equal(0, result.FocusIndex);
    }

    [Fact]
    public void MergeWithNext_JoinsNextLineCaretStays()
    {
        var result = LineOperations.MergeWithNext(["ab", "cd"], 0);

        Assert.Equal(["abcd"], result.Lines);
        Assert.Equal(0, result.FocusIndex);
        Assert.Equal(2, result.CaretIndex);
    }

    [Fact]
    public void MergeWithNext_OnLastLine_IsNoOp()
    {
        var result = LineOperations.MergeWithNext(["ab"], 0);

        Assert.Equal(["ab"], result.Lines);
        Assert.Equal(0, result.FocusIndex);
        Assert.Equal(2, result.CaretIndex);
    }

    [Fact]
    public void SplitThenMerge_RoundTripsToOriginal()
    {
        string[] original = ["alpha beta", "gamma"];

        var split = LineOperations.SplitLine(original, 0, 5);
        var merged = LineOperations.MergeWithPrevious(split.Lines, split.FocusIndex);

        Assert.Equal(original, merged.Lines);
        Assert.Equal(5, merged.CaretIndex);
    }
}
