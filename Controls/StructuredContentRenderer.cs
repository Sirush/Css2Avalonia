using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Documents;
using Avalonia.Layout;
using Avalonia.Media;
using Css2Avalonia.Css;
using Css2Avalonia.Parser;

namespace Css2Avalonia.Controls;

public static class StructuredContentRenderer
{
    public static Control Render(List<HtmlNode> nodes, CssStylesheet? stylesheet = null)
    {
        if (stylesheet != null)
            PreResolveStyles(nodes, stylesheet);

        if (nodes.Count == 0)
            return new SelectableTextBlock { Text = "" };

        if (nodes.Count == 1 && nodes[0] is HtmlTextNode singleText)
            return new SelectableTextBlock { Text = singleText.Text, TextWrapping = TextWrapping.Wrap };

        if (IsAllInline(nodes))
            return RenderInlineContainer(nodes);

        var panel = new StackPanel { Spacing = 2 };
        foreach (var node in nodes)
            panel.Children.Add(RenderNode(node));
        return panel;
    }

    private static void PreResolveStyles(List<HtmlNode> nodes, CssStylesheet stylesheet)
    {
        foreach (var node in nodes)
        {
            if (node is not HtmlElementNode el) continue;

            var cssStyles = stylesheet.ResolveStyles(el.Tag, el.Data);
            foreach (var (k, v) in cssStyles)
            {
                if (!el.Style.ContainsKey(k))
                    el.Style[k] = v;
            }

            foreach (var key in el.Style.Keys.ToList())
                el.Style[key] = CssResolver.ResolveVariables(el.Style[key]);

            var mapped = CssResolver.MapLogicalProperties(el.Style);
            el.Style.Clear();
            foreach (var (k, v) in mapped)
                el.Style[k] = v;

            PreResolveStyles(el.Children, stylesheet);
        }
    }

    private static Control RenderNode(HtmlNode node)
    {
        return node switch
        {
            HtmlTextNode text => new SelectableTextBlock { Text = text.Text, TextWrapping = TextWrapping.Wrap },
            HtmlElementNode el => RenderElement(el),
            _ => new SelectableTextBlock { Text = "?" }
        };
    }

    private static Control RenderElement(HtmlElementNode el)
    {
        el.Style.TryGetValue("display", out var display);

        if (display == "none")
            return new Panel { IsVisible = false };

        var control = display switch
        {
            "flex" or "inline-flex" => RenderFlex(el),
            "inline-block" => RenderInlineBlock(el),
            _ => el.Tag switch
            {
                "div" or "p" => RenderDiv(el),
                "span" => RenderSpanOrBlock(el),
                "br" => RenderBr(),
                "ul" => RenderList(el, ordered: false),
                "ol" => RenderList(el, ordered: true),
                "li" => RenderListItem(el),
                "table" => RenderTable(el),
                "ruby" => RenderRuby(el),
                "img" => RenderImage(el),
                "a" => RenderLink(el),
                "details" => RenderDetails(el),
                "summary" => RenderDiv(el),
                "thead" or "tbody" or "tfoot" => RenderTableSection(el),
                "tr" or "td" or "th" => RenderDiv(el),
                _ => RenderDiv(el)
            }
        };

        ApplyStyles(control, el.Style);
        return WrapWithBorderIfNeeded(control, el.Style);
    }

    private static Control RenderSpanOrBlock(HtmlElementNode el)
    {
        if (el.Style.TryGetValue("display", out var display) && display == "block")
            return RenderDiv(el);

        if (HasBlockDescendants(el))
            return RenderDiv(el);

        return RenderSpan(el);
    }

    private static Control RenderInlineBlock(HtmlElementNode el)
    {
        return RenderDiv(el);
    }

    private static Control RenderDiv(HtmlElementNode el)
    {
        if (el.Children.Count == 0)
            return new Panel();

        if (IsAllInline(el.Children))
            return RenderInlineContainer(el.Children);

        var panel = new StackPanel { Spacing = 1 };
        foreach (var child in el.Children)
            panel.Children.Add(RenderNode(child));
        return panel;
    }

    private static Control RenderFlex(HtmlElementNode el)
    {
        if (el.Children.Count == 0)
            return new Panel();

        el.Style.TryGetValue("flex-direction", out var direction);
        if (direction == null) el.Style.TryGetValue("flexDirection", out direction);
        el.Style.TryGetValue("flex-wrap", out var wrap);
        if (wrap == null) el.Style.TryGetValue("flexWrap", out wrap);

        if (wrap == "wrap")
        {
            var wrapPanel = new WrapPanel
            {
                Orientation = direction == "column" ? Orientation.Vertical : Orientation.Horizontal
            };
            foreach (var child in el.Children)
                wrapPanel.Children.Add(RenderNode(child));
            return wrapPanel;
        }

        var panel = new StackPanel
        {
            Orientation = direction == "column" ? Orientation.Vertical : Orientation.Horizontal,
            Spacing = 2
        };
        foreach (var child in el.Children)
            panel.Children.Add(RenderNode(child));
        return panel;
    }

    private static Control WrapWithBorderIfNeeded(Control control, Dictionary<string, string> style)
    {
        Thickness? borderThickness = null;
        IBrush? borderBrush = null;
        CornerRadius? cornerRadius = null;
        IBrush? bgBrush = null;
        Thickness? padding = null;

        foreach (var (key, value) in style)
        {
            switch (key)
            {
                case "border":
                    if (CssResolver.ParseBorderShorthand(value) is var (bt, bb))
                    {
                        borderThickness = bt;
                        borderBrush ??= bb;
                    }
                    break;
                case "border-width" or "borderWidth":
                    if (CssResolver.ParseBorderWidth(value) is { } bw)
                        borderThickness = bw;
                    break;
                case "border-color" or "borderColor":
                    if (CssResolver.ParseColor(value) is { } bc)
                        borderBrush = bc;
                    break;
                case "border-style" or "borderStyle":
                    if (value is "none" or "hidden")
                        borderThickness = new Thickness(0);
                    else
                        borderThickness ??= new Thickness(1);
                    break;
                case "border-top":
                    if (CssResolver.ParseBorderShorthand(value) is var (btt, btb))
                    {
                        var existing = borderThickness ?? new Thickness(0);
                        borderThickness = new Thickness(existing.Left, btt.Top, existing.Right, existing.Bottom);
                        borderBrush ??= btb;
                    }
                    break;
                case "border-right":
                    if (CssResolver.ParseBorderShorthand(value) is var (brt, brb))
                    {
                        var existing = borderThickness ?? new Thickness(0);
                        borderThickness = new Thickness(existing.Left, existing.Top, brt.Top, existing.Bottom);
                        borderBrush ??= brb;
                    }
                    break;
                case "border-bottom":
                    if (CssResolver.ParseBorderShorthand(value) is var (bbt, bbb))
                    {
                        var existing = borderThickness ?? new Thickness(0);
                        borderThickness = new Thickness(existing.Left, existing.Top, existing.Right, bbt.Top);
                        borderBrush ??= bbb;
                    }
                    break;
                case "border-left":
                    if (CssResolver.ParseBorderShorthand(value) is var (blt, blb))
                    {
                        var existing = borderThickness ?? new Thickness(0);
                        borderThickness = new Thickness(blt.Top, existing.Top, existing.Right, existing.Bottom);
                        borderBrush ??= blb;
                    }
                    break;
                case "border-radius" or "borderRadius" or "-webkit-border-radius":
                    cornerRadius = CssResolver.ParseCornerRadius(value);
                    break;
                case "backgroundColor" or "background-color":
                    bgBrush = CssResolver.ParseColor(value);
                    break;
                case "padding":
                    padding = CssResolver.ParseThickness(value);
                    break;
                case "padding-top" or "paddingTop":
                    if (CssResolver.ParseLength(value) is { } pt)
                    {
                        var p = padding ?? new Thickness(0);
                        padding = new Thickness(p.Left, pt, p.Right, p.Bottom);
                    }
                    break;
                case "padding-bottom" or "paddingBottom":
                    if (CssResolver.ParseLength(value) is { } pb)
                    {
                        var p = padding ?? new Thickness(0);
                        padding = new Thickness(p.Left, p.Top, p.Right, pb);
                    }
                    break;
                case "padding-left" or "paddingLeft":
                    if (CssResolver.ParseLength(value) is { } pl)
                    {
                        var p = padding ?? new Thickness(0);
                        padding = new Thickness(pl, p.Top, p.Right, p.Bottom);
                    }
                    break;
                case "padding-right" or "paddingRight":
                    if (CssResolver.ParseLength(value) is { } pr)
                    {
                        var p = padding ?? new Thickness(0);
                        padding = new Thickness(p.Left, p.Top, pr, p.Bottom);
                    }
                    break;
            }
        }

        bool needsBorder = borderThickness != null || cornerRadius != null || bgBrush != null || padding != null;
        if (!needsBorder)
            return control;

        if (control is Border existingBorder && existingBorder.Child != null)
        {
            if (borderThickness != null) existingBorder.BorderThickness = borderThickness.Value;
            if (borderBrush != null) existingBorder.BorderBrush = borderBrush;
            if (cornerRadius != null) existingBorder.CornerRadius = cornerRadius.Value;
            if (bgBrush != null) existingBorder.Background = bgBrush;
            if (padding != null) existingBorder.Padding = padding.Value;
            return existingBorder;
        }

        var border = new Border
        {
            Child = control,
            BorderThickness = borderThickness ?? new Thickness(0),
            BorderBrush = borderBrush ?? Brushes.Gray,
        };
        if (cornerRadius != null) border.CornerRadius = cornerRadius.Value;
        if (bgBrush != null) border.Background = bgBrush;
        if (padding != null) border.Padding = padding.Value;
        return border;
    }

    private static Control RenderSpan(HtmlElementNode el)
    {
        if (el.Children.Count == 0)
            return new SelectableTextBlock { Text = "" };

        return RenderInlineContainer(el.Children);
    }

    private static Control RenderBr()
    {
        return new Panel { Height = 4 };
    }

    private static Control RenderList(HtmlElementNode el, bool ordered)
    {
        var panel = new StackPanel { Spacing = 2, Margin = new Thickness(16, 2, 0, 2) };
        int index = 1;

        foreach (var child in el.Children)
        {
            if (child is HtmlElementNode { Tag: "li" } liEl)
            {
                var itemPanel = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 4 };
                var bullet = new SelectableTextBlock
                {
                    Text = ordered ? $"{index}." : "\u2022",
                    VerticalAlignment = VerticalAlignment.Top,
                    MinWidth = 20
                };
                itemPanel.Children.Add(bullet);
                itemPanel.Children.Add(RenderNode(liEl));
                panel.Children.Add(itemPanel);
                index++;
            }
            else
            {
                panel.Children.Add(RenderNode(child));
            }
        }

        return panel;
    }

    private static Control RenderListItem(HtmlElementNode el)
    {
        if (el.Children.Count == 0)
            return new SelectableTextBlock { Text = "" };

        if (IsAllInline(el.Children))
            return RenderInlineContainer(el.Children);

        var panel = new StackPanel { Spacing = 1 };
        foreach (var child in el.Children)
            panel.Children.Add(RenderNode(child));
        return panel;
    }

    private static Control RenderTable(HtmlElementNode el)
    {
        var allRows = CollectTableRows(el);
        if (allRows.Count == 0)
            return new Panel();

        int maxCols = allRows.Max(r => r.Children.Count(c => c is HtmlElementNode { Tag: "td" or "th" }));
        if (maxCols == 0) maxCols = 1;

        var grid = new Grid();
        for (int c = 0; c < maxCols; c++)
            grid.ColumnDefinitions.Add(new ColumnDefinition(GridLength.Auto));

        for (int rowIdx = 0; rowIdx < allRows.Count; rowIdx++)
        {
            grid.RowDefinitions.Add(new RowDefinition(GridLength.Auto));
            var row = allRows[rowIdx];
            int colIdx = 0;

            foreach (var cell in row.Children.OfType<HtmlElementNode>())
            {
                if (cell.Tag is not ("td" or "th")) continue;
                if (colIdx >= maxCols) break;

                var cellContent = RenderDiv(cell);
                if (cell.Tag == "th" && cellContent is TextBlock tb)
                    tb.FontWeight = FontWeight.Bold;

                Grid.SetRow(cellContent, rowIdx);
                Grid.SetColumn(cellContent, colIdx);
                if (cell.ColSpan is > 1)
                    Grid.SetColumnSpan(cellContent, cell.ColSpan.Value);

                var border = new Border
                {
                    Child = cellContent,
                    Padding = new Thickness(4, 2),
                    BorderThickness = new Thickness(0, 0, 1, 1),
                    BorderBrush = Brushes.Gray
                };

                Grid.SetRow(border, rowIdx);
                Grid.SetColumn(border, colIdx);
                if (cell.ColSpan is > 1)
                    Grid.SetColumnSpan(border, cell.ColSpan.Value);

                grid.Children.Add(border);
                colIdx += cell.ColSpan ?? 1;
            }
        }

        return new Border
        {
            Child = grid,
            BorderThickness = new Thickness(1, 1, 0, 0),
            BorderBrush = Brushes.Gray,
            Margin = new Thickness(0, 4)
        };
    }

    private static List<HtmlElementNode> CollectTableRows(HtmlElementNode table)
    {
        var rows = new List<HtmlElementNode>();
        foreach (var child in table.Children.OfType<HtmlElementNode>())
        {
            if (child.Tag == "tr")
                rows.Add(child);
            else if (child.Tag is "thead" or "tbody" or "tfoot")
                rows.AddRange(child.Children.OfType<HtmlElementNode>().Where(c => c.Tag == "tr"));
        }
        return rows;
    }

    private static Control RenderTableSection(HtmlElementNode el)
    {
        var panel = new StackPanel();
        foreach (var child in el.Children)
            panel.Children.Add(RenderNode(child));
        return panel;
    }

    private static Control RenderRuby(HtmlElementNode el)
    {
        var baseText = "";
        var rubyText = "";

        foreach (var child in el.Children)
        {
            if (child is HtmlTextNode txt)
                baseText += txt.Text;
            else if (child is HtmlElementNode { Tag: "rt" } rt)
                rubyText += string.Join("", rt.Children.OfType<HtmlTextNode>().Select(t => t.Text));
            else if (child is HtmlElementNode { Tag: "rp" })
                continue;
            else if (child is HtmlElementNode span)
                baseText += string.Join("", span.Children.OfType<HtmlTextNode>().Select(t => t.Text));
        }

        var panel = new StackPanel { HorizontalAlignment = HorizontalAlignment.Center };

        if (!string.IsNullOrEmpty(rubyText))
        {
            panel.Children.Add(new SelectableTextBlock
            {
                Text = rubyText,
                FontSize = 9,
                HorizontalAlignment = HorizontalAlignment.Center,
                Foreground = Brushes.Gray
            });
        }

        panel.Children.Add(new SelectableTextBlock
        {
            Text = baseText,
            HorizontalAlignment = HorizontalAlignment.Center
        });

        return new Border { Child = panel, Margin = new Thickness(1, 0) };
    }

    private static Control RenderImage(HtmlElementNode el)
    {
        var image = new Image();
        if (el.Width.HasValue) image.Width = el.Width.Value;
        if (el.Height.HasValue) image.Height = el.Height.Value;
        image.MaxHeight = 200;
        image.MaxWidth = 400;
        return image;
    }

    private static Control RenderLink(HtmlElementNode el)
    {
        var content = RenderDiv(el);
        if (content is TextBlock tb)
        {
            tb.Foreground = Brushes.CornflowerBlue;
            tb.TextDecorations = TextDecorations.Underline;
            tb.Cursor = new Avalonia.Input.Cursor(Avalonia.Input.StandardCursorType.Hand);
        }
        return content;
    }

    private static Control RenderDetails(HtmlElementNode el)
    {
        HtmlElementNode? summaryNode = null;
        var contentChildren = new List<HtmlNode>();

        foreach (var child in el.Children)
        {
            if (child is HtmlElementNode { Tag: "summary" } s && summaryNode == null)
                summaryNode = s;
            else
                contentChildren.Add(child);
        }

        string summaryText = summaryNode != null ? GetTextContent(summaryNode) : "Details";

        var header = new TextBlock
        {
            Text = "▸ " + summaryText,
            FontSize = 11,
            FontWeight = FontWeight.Bold,
            Foreground = new SolidColorBrush(Color.Parse("#4a8ade")),
            Cursor = new Avalonia.Input.Cursor(Avalonia.Input.StandardCursorType.Hand)
        };

        var contentPanel = new StackPanel { Spacing = 2, IsVisible = false };
        foreach (var child in contentChildren)
            contentPanel.Children.Add(RenderNode(child));

        var container = new StackPanel { Spacing = 2 };
        container.Children.Add(header);
        container.Children.Add(contentPanel);

        header.Tapped += (_, _) =>
        {
            contentPanel.IsVisible = !contentPanel.IsVisible;
            header.Text = (contentPanel.IsVisible ? "▾ " : "▸ ") + summaryText;
        };

        return new Border
        {
            Child = container,
            BorderThickness = new Thickness(1),
            BorderBrush = new SolidColorBrush(Color.Parse("#cccccc")),
            CornerRadius = new CornerRadius(4),
            Padding = new Thickness(4, 2),
            Margin = new Thickness(0, 2)
        };
    }

    private static Control RenderInlineContainer(List<HtmlNode> nodes)
    {
        var textBlock = new SelectableTextBlock { TextWrapping = TextWrapping.Wrap };

        foreach (var node in nodes)
            AddInline(textBlock, node);

        return textBlock;
    }

    private static void AddInline(TextBlock textBlock, HtmlNode node)
    {
        switch (node)
        {
            case HtmlTextNode text:
                textBlock.Inlines?.Add(new Run(text.Text));
                break;

            case HtmlElementNode { Tag: "br" }:
                textBlock.Inlines?.Add(new LineBreak());
                break;

            case HtmlElementNode { Tag: "ruby" } ruby:
            {
                var baseText = "";
                var rtText = "";
                foreach (var c in ruby.Children)
                {
                    if (c is HtmlTextNode t) baseText += t.Text;
                    else if (c is HtmlElementNode { Tag: "rt" } rt)
                        rtText += string.Join("", rt.Children.OfType<HtmlTextNode>().Select(x => x.Text));
                    else if (c is HtmlElementNode { Tag: "rp" }) continue;
                }

                if (!string.IsNullOrEmpty(rtText))
                    textBlock.Inlines?.Add(new Run($"{baseText}({rtText})"));
                else
                    textBlock.Inlines?.Add(new Run(baseText));
                break;
            }

            case HtmlElementNode el when IsInlineTag(el.Tag) && !HasBlockDescendants(el):
            {
                var run = new Run(GetTextContent(el));
                ApplyRunStyles(run, el.Style);
                textBlock.Inlines?.Add(run);
                break;
            }

            case HtmlElementNode el:
            {
                foreach (var child in el.Children)
                    AddInline(textBlock, child);
                break;
            }
        }
    }

    private static void ApplyStyles(Control control, Dictionary<string, string> style)
    {
        foreach (var (key, value) in style)
        {
            switch (key)
            {
                case "color":
                    if (CssResolver.ParseColor(value) is { } fg)
                    {
                        if (control is TextBlock tb) tb.Foreground = fg;
                        else if (control is Border b && b.Child is TextBlock ctb) ctb.Foreground = fg;
                    }
                    break;
                case "fontSize" or "font-size":
                    if (CssResolver.ParseFontSize(value) is { } fs && control is TextBlock ftb)
                        ftb.FontSize = fs;
                    break;
                case "fontWeight" or "font-weight":
                    if (CssResolver.ParseFontWeight(value) is { } fw && control is TextBlock fwtb)
                        fwtb.FontWeight = fw;
                    break;
                case "fontStyle" or "font-style":
                    if (CssResolver.ParseFontStyle(value) is { } fst && control is TextBlock fstb)
                        fstb.FontStyle = fst;
                    break;
                case "textDecorationLine" or "text-decoration-line" or "textDecoration" or "text-decoration":
                    if (CssResolver.ParseTextDecoration(value) is { } td && control is TextBlock tdtb)
                        tdtb.TextDecorations = td;
                    break;
                case "margin":
                    if (CssResolver.ParseThickness(value) is { } m)
                        control.Margin = m;
                    break;
                case "margin-top" or "marginTop":
                    if (CssResolver.ParseLength(value) is { } mt)
                    {
                        var cm = control.Margin;
                        control.Margin = new Thickness(cm.Left, mt, cm.Right, cm.Bottom);
                    }
                    break;
                case "margin-bottom" or "marginBottom":
                    if (CssResolver.ParseLength(value) is { } mb)
                    {
                        var cm = control.Margin;
                        control.Margin = new Thickness(cm.Left, cm.Top, cm.Right, mb);
                    }
                    break;
                case "margin-left" or "marginLeft":
                    if (CssResolver.ParseLength(value) is { } ml)
                    {
                        var cm = control.Margin;
                        control.Margin = new Thickness(ml, cm.Top, cm.Right, cm.Bottom);
                    }
                    break;
                case "margin-right" or "marginRight":
                    if (CssResolver.ParseLength(value) is { } mr)
                    {
                        var cm = control.Margin;
                        control.Margin = new Thickness(cm.Left, cm.Top, mr, cm.Bottom);
                    }
                    break;
                case "textAlign" or "text-align":
                    if (control is TextBlock tatb)
                        tatb.TextAlignment = value switch
                        {
                            "center" => TextAlignment.Center,
                            "right" or "end" => TextAlignment.Right,
                            "justify" => TextAlignment.Justify,
                            _ => TextAlignment.Left
                        };
                    break;
                case "verticalAlign" or "vertical-align":
                    if (value is "top" or "middle" or "bottom" or "baseline")
                    {
                        control.VerticalAlignment = value switch
                        {
                            "top" => VerticalAlignment.Top,
                            "middle" => VerticalAlignment.Center,
                            "bottom" => VerticalAlignment.Bottom,
                            _ => VerticalAlignment.Stretch
                        };
                    }
                    else if (value is "super" or "sub")
                    {
                        // Approximate superscript/subscript with margin shift
                        var shift = value == "super" ? -4.0 : 4.0;
                        var cm = control.Margin;
                        control.Margin = new Thickness(cm.Left, cm.Top + shift, cm.Right, cm.Bottom - shift);
                    }
                    else if (CssResolver.ParseLength(value) is { } vaLen)
                    {
                        var cm = control.Margin;
                        control.Margin = new Thickness(cm.Left, cm.Top - vaLen, cm.Right, cm.Bottom + vaLen);
                    }
                    break;
                case "display" when value == "none":
                    control.IsVisible = false;
                    break;
                case "width":
                    if (CssResolver.ParseLength(value) is { } w)
                        control.Width = w;
                    break;
                case "height":
                    if (CssResolver.ParseLength(value) is { } h)
                        control.Height = h;
                    break;
                case "max-width" or "maxWidth":
                    if (CssResolver.ParseLength(value) is { } mw)
                        control.MaxWidth = mw;
                    break;
                case "max-height" or "maxHeight":
                    if (CssResolver.ParseLength(value) is { } mh)
                        control.MaxHeight = mh;
                    break;
                case "min-width" or "minWidth":
                    if (CssResolver.ParseLength(value) is { } minw)
                        control.MinWidth = minw;
                    break;
                case "overflow":
                    if (value == "hidden")
                        control.ClipToBounds = true;
                    break;
                case "letter-spacing" or "letterSpacing":
                    if (CssResolver.ParseLength(value) is { } ls && control is TextBlock lstb)
                        lstb.LetterSpacing = ls;
                    break;
                case "line-height" or "lineHeight":
                    if (CssResolver.ParseLength(value) is { } lh && control is TextBlock lhtb)
                        lhtb.LineHeight = lh;
                    break;
                case "white-space" or "whiteSpace":
                    if (value == "nowrap" && control is TextBlock wstb)
                        wstb.TextWrapping = TextWrapping.NoWrap;
                    break;
                case "text-indent" or "textIndent":
                    if (CssResolver.ParseLength(value) is { } ti && ti > 0)
                    {
                        var cm = control.Margin;
                        control.Margin = new Thickness(cm.Left + ti, cm.Top, cm.Right, cm.Bottom);
                    }
                    break;
            }
        }
    }

    private static void ApplyRunStyles(Run run, Dictionary<string, string> style)
    {
        foreach (var (key, value) in style)
        {
            switch (key)
            {
                case "color":
                    if (CssResolver.ParseColor(value) is { } fg)
                        run.Foreground = fg;
                    break;
                case "fontSize" or "font-size":
                    if (CssResolver.ParseFontSize(value) is { } fs)
                        run.FontSize = fs;
                    break;
                case "fontWeight" or "font-weight":
                    if (CssResolver.ParseFontWeight(value) is { } fw)
                        run.FontWeight = fw;
                    break;
                case "fontStyle" or "font-style":
                    if (CssResolver.ParseFontStyle(value) is { } fst)
                        run.FontStyle = fst;
                    break;
                case "textDecorationLine" or "text-decoration-line" or "textDecoration" or "text-decoration":
                    if (CssResolver.ParseTextDecoration(value) is { } td)
                        run.TextDecorations = td;
                    break;
            }
        }
    }

    private static bool IsAllInline(List<HtmlNode> nodes)
    {
        return nodes.All(n => n is HtmlTextNode ||
                              (n is HtmlElementNode el && IsInlineTag(el.Tag) && !IsBlockByStyle(el)
                               && !HasBlockDescendants(el)));
    }

    private static bool IsBlockByStyle(HtmlElementNode el)
    {
        return el.Style.TryGetValue("display", out var d) && d is "block" or "flex" or "table";
    }

    private static bool HasBlockDescendants(HtmlElementNode el, int maxDepth = 6)
    {
        if (maxDepth <= 0) return false;
        foreach (var child in el.Children)
        {
            if (child is not HtmlElementNode childEl) continue;
            if (!IsInlineTag(childEl.Tag) || IsBlockByStyle(childEl))
                return true;
            if (HasBlockDescendants(childEl, maxDepth - 1))
                return true;
        }
        return false;
    }

    private static bool IsInlineTag(string tag)
    {
        return tag is "span" or "a" or "ruby" or "rt" or "rp" or "br" or "b" or "i" or "em" or "strong" or "small" or "sub" or "sup";
    }

    private static string GetTextContent(HtmlElementNode el)
    {
        return string.Join("", el.Children.Select(GetNodeText));
    }

    private static string GetNodeText(HtmlNode node)
    {
        return node switch
        {
            HtmlTextNode t => t.Text,
            HtmlElementNode e => string.Join("", e.Children.Select(GetNodeText)),
            _ => ""
        };
    }
}
