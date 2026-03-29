namespace Css2Avalonia.Parser;

public abstract class HtmlNode;

public class HtmlTextNode : HtmlNode
{
    public required string Text { get; init; }
}

public class HtmlElementNode : HtmlNode
{
    public required string Tag { get; init; }
    public List<HtmlNode> Children { get; init; } = [];
    public Dictionary<string, string> Style { get; init; } = [];
    public Dictionary<string, string> Data { get; init; } = [];
    public string? Lang { get; init; }
    public string? Href { get; init; }
    public string? Title { get; init; }
    public int? ColSpan { get; init; }
    public int? RowSpan { get; init; }
    public string? ImagePath { get; init; }
    public int? Width { get; init; }
    public int? Height { get; init; }
}
