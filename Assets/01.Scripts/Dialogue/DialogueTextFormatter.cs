using System;
using System.Text;
using System.Text.RegularExpressions;

public static class DialogueTextFormatter
{
    private static readonly Regex Tokens = new Regex(
        @"<(?:[^>""']|""[^""]*""|'[^']*')*>|\s+|[^<\s]+|<", RegexOptions.Compiled);

    public static string WrapWords(string text)
    {
        if (string.IsNullOrEmpty(text))
        {
            return string.Empty;
        }

        StringBuilder result = new StringBuilder(text.Length);
        StringBuilder word = new StringBuilder();
        bool hasText = false;
        bool isUnparsed = false;
        foreach (Match match in Tokens.Matches(text))
        {
            string token = match.Value;
            if (isUnparsed)
            {
                result.Append(token);
                if (token.Equals("</noparse>", StringComparison.OrdinalIgnoreCase))
                {
                    isUnparsed = false;
                }
                continue;
            }

            bool isTag = token.Length > 1 && token[0] == '<' && token[token.Length - 1] == '>';
            if (isTag)
            {
                // Rebuild word spans instead of nesting existing or unmatched no-break tags.
                if (token.Equals("<nobr>", StringComparison.OrdinalIgnoreCase) ||
                    token.Equals("</nobr>", StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }
                if (token.Equals("<noparse>", StringComparison.OrdinalIgnoreCase))
                {
                    FlushWord(result, word, ref hasText);
                    result.Append(token);
                    isUnparsed = true;
                    continue;
                }
                if (token.Equals("<br>", StringComparison.OrdinalIgnoreCase) ||
                    token.Equals("<br/>", StringComparison.OrdinalIgnoreCase) ||
                    token.Equals("<br />", StringComparison.OrdinalIgnoreCase) ||
                    token.Equals("<page>", StringComparison.OrdinalIgnoreCase))
                {
                    FlushWord(result, word, ref hasText);
                    result.Append(token);
                    continue;
                }
            }
            else if (char.IsWhiteSpace(token[0]))
            {
                FlushWord(result, word, ref hasText);
                result.Append(token);
                continue;
            }
            else
            {
                hasText = true;
            }

            word.Append(token);
        }
        FlushWord(result, word, ref hasText);
        return result.ToString();
    }

    private static void FlushWord(StringBuilder result, StringBuilder word, ref bool hasText)
    {
        if (word.Length == 0)
        {
            return;
        }
        if (hasText)
        {
            result.Append("<nobr>");
        }
        result.Append(word);
        if (hasText)
        {
            result.Append("</nobr>");
        }
        word.Clear();
        hasText = false;
    }
}
