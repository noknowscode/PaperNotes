using PaperNotes.Controls;
using static PaperNotes.Controls.KeywordStyler;

namespace PaperNotes.Tests;

public sealed class KeywordStylerTests
{
    [Fact]
    public void Tokenize_RoundTripsText()
    {
        const string line = "const ridge = []; // 3 items";
        var joined = string.Concat(Tokenize(line).Select(t => t.Text));
        Assert.Equal(line, joined);
    }

    [Fact]
    public void Tokenize_MarksKeywordsAndPunctuation()
    {
        var tokens = Tokenize("return ridge;");

        Assert.Equal(TokenKind.Keyword, tokens[0].Kind);       // return
        Assert.Equal(TokenKind.Plain, tokens[1].Kind);         // " ridge" split: space+word
        Assert.Equal(TokenKind.Punctuation, tokens[^1].Kind);  // ;
    }

    [Fact]
    public void Tokenize_KeywordInsideIdentifier_StaysPlain()
    {
        var tokens = Tokenize("iffy formation");
        Assert.All(tokens, t => Assert.NotEqual(TokenKind.Keyword, t.Kind));
    }

    [Fact]
    public void Tokenize_EmptyLine_YieldsNothing()
    {
        Assert.Empty(Tokenize(""));
    }

    [Fact]
    public void Tokenize_Comment_RunsToEndOfLine()
    {
        var tokens = Tokenize("ReadingStore // local first; the pool has no wifi");

        Assert.Equal(TokenKind.Comment, tokens[^1].Kind);
        Assert.Equal("// local first; the pool has no wifi", tokens[^1].Text);
        Assert.Equal(TokenKind.Plain, tokens[0].Kind);
    }

    [Fact]
    public void Tokenize_SingleSlash_IsNotAComment()
    {
        var tokens = Tokenize("miles/hour");

        Assert.All(tokens, t => Assert.NotEqual(TokenKind.Comment, t.Kind));
    }

    [Fact]
    public void Tokenize_CommentLine_RoundTripsText()
    {
        const string line = "  Shell // TabBar navigation, three regions";
        Assert.Equal(line, string.Concat(Tokenize(line).Select(t => t.Text)));
    }
}
