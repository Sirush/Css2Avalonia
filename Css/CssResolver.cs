using System.Collections.Generic;
using Avalonia;
using Avalonia.Media;

namespace Css2Avalonia.Css;

public static class CssResolver
{
    private const double BaseFontSize = 14.0;
    private static readonly Dictionary<string, IBrush?> BrushCache = new();

    public static IBrush? ParseColor(string value)
    {
        if (BrushCache.TryGetValue(value, out var cached))
            return cached;

        IBrush? brush = null;
        try
        {
            if (Color.TryParse(value, out var color))
                brush = new SolidColorBrush(color);
        }
        catch { }

        BrushCache[value] = brush;
        return brush;
    }

    public static double? ParseFontSize(string value, double parentFontSize = BaseFontSize)
    {
        value = value.Trim();

        if (value.EndsWith("rem"))
        {
            if (double.TryParse(value[..^3], out var rem))
                return rem * BaseFontSize;
        }
        else if (value.EndsWith("em"))
        {
            if (double.TryParse(value[..^2], out var em))
                return em * parentFontSize;
        }
        else if (value.EndsWith("px"))
        {
            if (double.TryParse(value[..^2], out var px))
                return px;
        }
        else if (value.EndsWith("pt"))
        {
            if (double.TryParse(value[..^2], out var pt))
                return pt * 1.333;
        }
        else if (value.EndsWith("%"))
        {
            if (double.TryParse(value[..^1], out var pct))
                return parentFontSize * pct / 100.0;
        }
        else if (double.TryParse(value, out var num))
        {
            return num;
        }

        return value switch
        {
            "xx-small" => 8,
            "x-small" => 10,
            "small" => 12,
            "medium" => 14,
            "large" => 16,
            "x-large" => 20,
            "xx-large" => 24,
            _ => null
        };
    }

    public static FontWeight? ParseFontWeight(string value)
    {
        return value.Trim().ToLowerInvariant() switch
        {
            "normal" => FontWeight.Normal,
            "bold" => FontWeight.Bold,
            "lighter" => FontWeight.Light,
            "bolder" => FontWeight.Bold,
            _ when int.TryParse(value, out var w) => (FontWeight)w,
            _ => null
        };
    }

    public static FontStyle? ParseFontStyle(string value)
    {
        return value.Trim().ToLowerInvariant() switch
        {
            "normal" => FontStyle.Normal,
            "italic" => FontStyle.Italic,
            "oblique" => FontStyle.Oblique,
            _ => null
        };
    }

    public static TextDecorationCollection? ParseTextDecoration(string value)
    {
        return value.Trim().ToLowerInvariant() switch
        {
            "underline" => TextDecorations.Underline,
            "line-through" => TextDecorations.Strikethrough,
            "none" => null,
            _ => null
        };
    }

    public static Thickness? ParseThickness(string value)
    {
        var parts = value.Trim().Split(' ', StringSplitOptions.RemoveEmptyEntries);
        var values = parts.Select(p => ParseLength(p) ?? 0).ToArray();

        return values.Length switch
        {
            1 => new Thickness(values[0]),
            2 => new Thickness(values[1], values[0], values[1], values[0]),
            3 => new Thickness(values[1], values[0], values[1], values[2]),
            4 => new Thickness(values[3], values[0], values[1], values[2]),
            _ => null
        };
    }

    public static double? ParseLength(string value)
    {
        value = value.Trim();
        if (value == "auto" || value == "none") return null;
        if (value.EndsWith("px") && double.TryParse(value[..^2], out var px)) return px;
        if (value.EndsWith("em") && double.TryParse(value[..^2], out var em)) return em * BaseFontSize;
        if (value.EndsWith("rem") && double.TryParse(value[..^3], out var rem)) return rem * BaseFontSize;
        if (value.EndsWith("%") && double.TryParse(value[..^1], out var pct)) return pct;
        if (double.TryParse(value, out var num)) return num;
        return null;
    }

    public static CornerRadius? ParseCornerRadius(string value)
    {
        var parts = value.Trim().Split(' ', StringSplitOptions.RemoveEmptyEntries);
        var values = parts.Select(p => ParseLength(p) ?? 0).ToArray();

        return values.Length switch
        {
            1 => new CornerRadius(values[0]),
            2 => new CornerRadius(values[0], values[1], values[0], values[1]),
            3 => new CornerRadius(values[0], values[1], values[2], values[1]),
            4 => new CornerRadius(values[0], values[1], values[2], values[3]),
            _ => null
        };
    }

    public static (Thickness thickness, IBrush? brush)? ParseBorderShorthand(string value)
    {
        var parts = value.Trim().Split(' ', StringSplitOptions.RemoveEmptyEntries);
        if (parts.Length == 0) return null;

        double width = 1;
        IBrush? brush = null;

        foreach (var part in parts)
        {
            if (part is "solid" or "dashed" or "dotted" or "double" or "groove" or "ridge" or "inset" or "outset" or "none" or "hidden")
                continue;

            if (ParseLength(part) is { } len)
            {
                width = len;
                continue;
            }

            if (ParseColor(part) is { } color)
            {
                brush = color;
            }
        }

        return (new Thickness(width), brush);
    }

    public static Thickness? ParseBorderWidth(string value) => ParseThickness(value);

    public static string ResolveVariables(string value)
    {
        if (!value.Contains("var("))
            return value;

        int maxIterations = 10;
        while (value.Contains("var(") && maxIterations-- > 0)
        {
            int start = value.IndexOf("var(", StringComparison.Ordinal);
            int depth = 0;
            int end = -1;
            for (int i = start + 4; i < value.Length; i++)
            {
                if (value[i] == '(') depth++;
                else if (value[i] == ')')
                {
                    if (depth == 0) { end = i; break; }
                    depth--;
                }
            }
            if (end < 0) break;

            string inner = value[(start + 4)..end];

            int commaPos = -1;
            int innerDepth = 0;
            for (int i = 0; i < inner.Length; i++)
            {
                if (inner[i] == '(') innerDepth++;
                else if (inner[i] == ')') innerDepth--;
                else if (inner[i] == ',' && innerDepth == 0) { commaPos = i; break; }
            }

            string replacement = commaPos >= 0 ? inner[(commaPos + 1)..].Trim() : "";
            value = value[..start] + replacement + value[(end + 1)..];
        }

        return value.Trim();
    }

    private static readonly Dictionary<string, string> LogicalPropertyMap = new()
    {
        ["margin-block-start"] = "margin-top",
        ["margin-block-end"] = "margin-bottom",
        ["margin-inline-start"] = "margin-left",
        ["margin-inline-end"] = "margin-right",
        ["padding-block-start"] = "padding-top",
        ["padding-block-end"] = "padding-bottom",
        ["padding-inline-start"] = "padding-left",
        ["padding-inline-end"] = "padding-right",
        ["border-block-start"] = "border-top",
        ["border-block-end"] = "border-bottom",
        ["border-inline-start"] = "border-left",
        ["border-inline-end"] = "border-right",
        ["border-block-start-color"] = "border-top-color",
        ["border-block-end-color"] = "border-bottom-color",
        ["border-inline-start-color"] = "border-left-color",
        ["border-inline-end-color"] = "border-right-color",
        ["border-block-start-style"] = "border-top-style",
        ["border-block-end-style"] = "border-bottom-style",
        ["border-inline-start-style"] = "border-left-style",
        ["border-inline-end-style"] = "border-right-style",
        ["border-block-start-width"] = "border-top-width",
        ["border-block-end-width"] = "border-bottom-width",
        ["border-inline-start-width"] = "border-left-width",
        ["border-inline-end-width"] = "border-right-width",
    };

    private static readonly Dictionary<string, string[]> LogicalShorthandMap = new()
    {
        ["margin-block"] = ["margin-top", "margin-bottom"],
        ["margin-inline"] = ["margin-left", "margin-right"],
        ["padding-block"] = ["padding-top", "padding-bottom"],
        ["padding-inline"] = ["padding-left", "padding-right"],
    };

    public static Dictionary<string, string> MapLogicalProperties(Dictionary<string, string> styles)
    {
        var result = new Dictionary<string, string>();
        foreach (var (key, value) in styles)
        {
            if (LogicalPropertyMap.TryGetValue(key, out var physical))
            {
                result.TryAdd(physical, value);
            }
            else if (LogicalShorthandMap.TryGetValue(key, out var physicals))
            {
                var parts = value.Trim().Split(' ', StringSplitOptions.RemoveEmptyEntries);
                result.TryAdd(physicals[0], parts[0]);
                result.TryAdd(physicals[1], parts.Length > 1 ? parts[1] : parts[0]);
            }
            else
            {
                result[key] = value;
            }
        }
        return result;
    }
}
