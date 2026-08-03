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
}
