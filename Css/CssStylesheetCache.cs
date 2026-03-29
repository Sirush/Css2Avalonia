namespace Css2Avalonia.Css;

public class CssStylesheetCache
{
    private readonly Dictionary<string, CssStylesheet?> _cache = [];

    public void Load(IEnumerable<(string Name, string Css)> styles)
    {
        _cache.Clear();
        foreach (var (name, css) in styles)
        {
            _cache[name] = new CssStylesheet(css);
        }
    }

    public CssStylesheet? GetStylesheet(string dictName)
    {
        return _cache.GetValueOrDefault(dictName);
    }
}
