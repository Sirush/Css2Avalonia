using System.Text;
using System.Text.RegularExpressions;

namespace Css2Avalonia.Css;

public class CssStylesheet
{
    private readonly List<CssRule> _rules = [];

    public CssStylesheet(string cssText)
    {
        Parse(StripComments(cssText));
    }

    public Dictionary<string, string> ResolveStyles(string tag, Dictionary<string, string> data)
    {
        var result = new Dictionary<string, string>();
        foreach (var rule in _rules)
        {
            if (rule.Matches(tag, data))
            {
                foreach (var (prop, val) in rule.Properties)
                    result[prop] = val;
            }
        }
        return result;
    }

    private static string StripComments(string css)
    {
        var sb = new StringBuilder(css.Length);
        int i = 0;
        while (i < css.Length)
        {
            if (i + 1 < css.Length && css[i] == '/' && css[i + 1] == '*')
            {
                int end = css.IndexOf("*/", i + 2, StringComparison.Ordinal);
                i = end < 0 ? css.Length : end + 2;
            }
            else
            {
                sb.Append(css[i++]);
            }
        }
        return sb.ToString();
    }

    private void Parse(string css)
    {
        int i = 0;
        while (i < css.Length)
        {
            while (i < css.Length && char.IsWhiteSpace(css[i])) i++;
            if (i >= css.Length) break;

            if (css[i] == '@')
            {
                int braceDepth = 0;
                bool foundBrace = false;
                while (i < css.Length)
                {
                    if (css[i] == '{') { braceDepth++; foundBrace = true; }
                    else if (css[i] == '}') { braceDepth--; if (braceDepth <= 0 && foundBrace) { i++; break; } }
                    else if (css[i] == ';' && !foundBrace) { i++; break; }
                    i++;
                }
                continue;
            }

            int selectorStart = i;
            while (i < css.Length && css[i] != '{') i++;
            if (i >= css.Length) break;
            string selectorText = css[selectorStart..i].Trim();
            i++;

            int propsStart = i;
            int depth = 1;
            while (i < css.Length && depth > 0)
            {
                if (css[i] == '{') depth++;
                else if (css[i] == '}') depth--;
                if (depth > 0) i++;
            }
            string propsText = css[propsStart..i].Trim();
            if (i < css.Length) i++;

            if (string.IsNullOrWhiteSpace(selectorText)) continue;

            var properties = ParseProperties(propsText);
            if (properties.Count == 0) continue;

            var selectors = ParseSelectors(selectorText);
            if (selectors.Count > 0)
                _rules.Add(new CssRule { Selectors = selectors, Properties = properties });
        }
    }

    private static List<CssCompoundSelector> ParseSelectors(string selectorText)
    {
        var result = new List<CssCompoundSelector>();
        var parts = SplitByComma(selectorText);
        foreach (var part in parts)
        {
            var trimmed = part.Trim();
            if (string.IsNullOrEmpty(trimmed)) continue;

            var lastCompound = ExtractLastCompoundSelector(trimmed);
            if (lastCompound != null)
                result.Add(lastCompound);
        }
        return result;
    }

    private static List<string> SplitByComma(string text)
    {
        var parts = new List<string>();
        int depth = 0;
        int start = 0;
        for (int i = 0; i < text.Length; i++)
        {
            if (text[i] is '(' or '[') depth++;
            else if (text[i] is ')' or ']') depth--;
            else if (text[i] == ',' && depth == 0)
            {
                parts.Add(text[start..i]);
                start = i + 1;
            }
        }
        parts.Add(text[start..]);
        return parts;
    }

    private static CssCompoundSelector? ExtractLastCompoundSelector(string selector)
    {
        int lastStart = 0;
        int depth = 0;
        bool hasCombinators = false;
        for (int i = 0; i < selector.Length; i++)
        {
            if (selector[i] is '[' or '(') depth++;
            else if (selector[i] is ']' or ')') depth--;
            else if (depth == 0 && selector[i] is ' ' or '>' or '+' or '~')
            {
                hasCombinators = true;
                int next = i + 1;
                while (next < selector.Length && selector[next] is ' ' or '>' or '+' or '~')
                    next++;
                if (next < selector.Length)
                    lastStart = next;
                i = next - 1;
            }
        }

        var parsed = ParseCompoundSelector(selector[lastStart..]);

        // Tag-only selectors from complex selectors (with combinators) are too broad
        // without ancestor context — e.g. "table>tr>td>span" matching ALL spans
        if (parsed != null && parsed.DataKeys.Count == 0 && hasCombinators)
            return null;

        return parsed;
    }

    public static CssCompoundSelector? ParseCompoundSelector(string selector)
    {
        string? tagName = null;
        var dataKeys = new List<(string Key, string? Value)>();

        int i = 0;
        if (i < selector.Length && selector[i] is not ('[' or '.' or ':' or '#'))
        {
            int tagStart = i;
            while (i < selector.Length && selector[i] is not ('[' or '.' or ':' or '#'))
                i++;
            tagName = selector[tagStart..i].Trim();
            if (string.IsNullOrEmpty(tagName)) tagName = null;
        }

        while (i < selector.Length)
        {
            if (selector[i] == '[')
            {
                int bracketEnd = selector.IndexOf(']', i);
                if (bracketEnd < 0) break;
                string attrContent = selector[(i + 1)..bracketEnd].Trim();

                string attrName = attrContent;
                string? attrValue = null;

                int eqIdx = -1;
                foreach (var op in (ReadOnlySpan<string>)["~=", "^=", "$=", "*=", "|=", "="])
                {
                    int opIdx = attrContent.IndexOf(op, StringComparison.Ordinal);
                    if (opIdx >= 0)
                    {
                        attrName = attrContent[..opIdx].Trim();
                        string rawValue = attrContent[(opIdx + op.Length)..].Trim();
                        attrValue = rawValue.Trim('"', '\'');
                        eqIdx = opIdx;
                        break;
                    }
                }

                string? dataKey = CssAttrToDataKey(attrName);
                if (dataKey != null)
                    dataKeys.Add((dataKey, attrValue));

                i = bracketEnd + 1;
            }
            else if (selector[i] is ':' or '.' or '#')
            {
                break;
            }
            else
            {
                i++;
            }
        }

        if (tagName == null && dataKeys.Count == 0)
            return null;

        return new CssCompoundSelector { TagName = tagName, DataKeys = dataKeys };
    }

    public static string? CssAttrToDataKey(string cssAttr)
    {
        if (!cssAttr.StartsWith("data-sc", StringComparison.Ordinal))
            return null;

        string remainder = cssAttr["data-sc".Length..];
        if (remainder.Length == 0)
            return null;

        if (remainder[0] == '-')
            remainder = remainder[1..];

        return remainder.Length > 0 ? remainder : null;
    }

    private static Dictionary<string, string> ParseProperties(string propsText)
    {
        var props = new Dictionary<string, string>();
        int i = 0;
        while (i < propsText.Length)
        {
            while (i < propsText.Length && char.IsWhiteSpace(propsText[i])) i++;
            if (i >= propsText.Length) break;

            int propStart = i;
            while (i < propsText.Length && propsText[i] is not (':' or ';' or '}')) i++;
            if (i >= propsText.Length || propsText[i] != ':') { i++; continue; }
            string propName = propsText[propStart..i].Trim();
            i++;

            int valStart = i;
            int depth = 0;
            while (i < propsText.Length)
            {
                if (propsText[i] == '(') depth++;
                else if (propsText[i] == ')') depth--;
                else if (propsText[i] == ';' && depth == 0) break;
                else if (propsText[i] == '}' && depth == 0) break;
                i++;
            }
            string value = propsText[valStart..i].Trim();
            if (i < propsText.Length && propsText[i] == ';') i++;

            value = value.TrimEnd('!').Trim();
            if (value.EndsWith("!important", StringComparison.Ordinal))
                value = value[..^10].Trim();
            else if (value.EndsWith("important", StringComparison.Ordinal) && value.Length > 9 && value[^10] == '!')
                value = value[..^10].Trim();

            int impIdx = value.LastIndexOf("!important", StringComparison.Ordinal);
            if (impIdx >= 0)
                value = value[..impIdx].Trim();

            if (!string.IsNullOrEmpty(propName) && !string.IsNullOrEmpty(value))
                props[propName] = value;
        }
        return props;
    }
}

public class CssRule
{
    public required List<CssCompoundSelector> Selectors { get; init; }
    public required Dictionary<string, string> Properties { get; init; }

    public bool Matches(string tag, Dictionary<string, string> data)
    {
        return Selectors.Any(s => s.Matches(tag, data));
    }
}

public class CssCompoundSelector
{
    public string? TagName { get; init; }
    public List<(string Key, string? Value)> DataKeys { get; init; } = [];

    public bool Matches(string tag, Dictionary<string, string> data)
    {
        if (TagName != null && !tag.Equals(TagName, StringComparison.OrdinalIgnoreCase))
            return false;

        foreach (var (key, expectedValue) in DataKeys)
        {
            if (!data.TryGetValue(key, out var actualValue))
                return false;
            if (expectedValue != null && actualValue != expectedValue)
                return false;
        }

        return TagName != null || DataKeys.Count > 0;
    }
}
