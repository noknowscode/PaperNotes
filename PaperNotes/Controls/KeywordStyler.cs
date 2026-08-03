namespace PaperNotes.Controls;

/// <summary>
/// fig. 00 syntax weighting: no hue, hierarchy by weight and tone. Keywords
/// render heavy, punctuation drops to graphite, everything else is regular
/// ink. Pure tokenizer so it unit-tests without UI.
/// </summary>
public static class KeywordStyler
{
    public enum TokenKind { Plain, Keyword, Punctuation, Comment }

    public readonly record struct Token(string Text, TokenKind Kind);

    private static readonly HashSet<string> Keywords =
    [
        "function", "const", "let", "var", "for", "while", "do", "if", "else",
        "return", "new", "class", "import", "export", "await", "async",
        "true", "false", "null", "undefined", "switch", "case", "break",
        "continue", "try", "catch", "throw", "typeof", "in", "of",
    ];

    public static IReadOnlyList<Token> Tokenize(string line)
    {
        var tokens = new List<Token>();
        if (string.IsNullOrEmpty(line))
        {
            return tokens;
        }

        var i = 0;
        while (i < line.Length)
        {
            // fig. 00 annotations: everything from // onward is the sheet's
            // "human hand" — rendered in the red serif italic.
            if (line[i] == '/' && i + 1 < line.Length && line[i + 1] == '/')
            {
                tokens.Add(new Token(line[i..], TokenKind.Comment));
                break;
            }

            var c = line[i];
            if (char.IsLetter(c) || c == '_')
            {
                var start = i;
                while (i < line.Length && (char.IsLetterOrDigit(line[i]) || line[i] == '_'))
                {
                    i++;
                }

                var word = line[start..i];
                tokens.Add(new Token(word, Keywords.Contains(word) ? TokenKind.Keyword : TokenKind.Plain));
            }
            else if (char.IsWhiteSpace(c) || char.IsDigit(c))
            {
                var start = i;
                while (i < line.Length && (char.IsWhiteSpace(line[i]) || char.IsDigit(line[i])))
                {
                    i++;
                }

                tokens.Add(new Token(line[start..i], TokenKind.Plain));
            }
            else
            {
                var start = i;
                while (i < line.Length && !char.IsLetterOrDigit(line[i]) && line[i] != '_' && !char.IsWhiteSpace(line[i]))
                {
                    i++;
                }

                tokens.Add(new Token(line[start..i], TokenKind.Punctuation));
            }
        }

        return tokens;
    }
}
