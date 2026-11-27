using static BibDoc.Values;

namespace BibDoc;

/// <summary>
/// What the charts (docs/charts.md) and the layer's shapes take, checked as the frame is built,
/// and their props made plain for a renderer: numbers where it draws numbers.
/// </summary>
public sealed partial class Interpreter
{
    public const int MaxCells = 5000;    // a heatmap's cells, at most

    // The words a tone may be, besides a hex colour: the tones and the colour roles.
    private static readonly HashSet<string> ToneWords =
        ["neutral", "muted", "success", "warning", "danger", "accent", "primary", "ink", "faint", "surface", "raised", "border"];

    /// <summary>A tone: a tone's or a colour role's name, faded or not ("accent@0.2"), or a hex colour "#D9A441".</summary>
    public static bool IsTone(object? v)
    {
        if (v is not string s) return false;
        int at = s.LastIndexOf('@');
        if (at > 0) s = s[..at];
        if (s.StartsWith('#'))
            return s.Length is 4 or 7 or 9 && s[1..].All(char.IsAsciiHexDigit);
        return ToneWords.Contains(s);
    }

    private void CheckTone(string type, object? tone)
    {
        if (tone is not null && !IsTone(tone))
            _result.Warnings.Add($"{type}: tone '{Str(tone)}' is not a tone (accent, success, warning, danger, muted) or a hex colour like \"#D9A441\"");
    }

    // A record of a chart's items: {label, value, tone?}, the value a number.
    private Dictionary<string, object?> Item(string type, object? item, bool needValue = true)
    {
        if (item is not Dictionary<string, object?> r || (needValue && !r.ContainsKey("value")))
            throw new DocError($"{type}(): each item is a {{label, value}} record, not {Str(item)}");
        CheckTone(type, r.GetValueOrDefault("tone"));
        return r;
    }

    private static bool IsLength(object? v) => v is double || v is Dim;

    private void CheckChart(FrameNode node, List<FrameNode> siblings)
    {
        var p = node.Props;
        switch (node.Type)
        {
            case "series" or "dots":
                CheckTone(node.Type, p.GetValueOrDefault("tone"));
                if (node.Type == "series" && p.GetValueOrDefault("stack") is { } stack && Truthy(stack))
                {
                    // Series in one stack add up point by point: they share their xs.
                    string name = Str(stack);
                    var below = siblings.LastOrDefault(s => s.Type == "series" && s.Props.GetValueOrDefault("stack") is { } st && Truthy(st) && Str(st) == name);
                    if (below is not null && !((List<object?>)below.Props["xs"]!).SequenceEqual((List<object?>)p["xs"]!))
                        throw new DocError($"series '{Str(p.GetValueOrDefault("label"))}' is in stack '{name}' with '{Str(below.Props.GetValueOrDefault("label"))}', and has other xs: series in a stack add up at the same xs");
                    p["stack"] = name;
                }
                break;
            case "bars":
            {
                if (p.GetValueOrDefault("items") is not List<object?> bars)
                    throw new DocError("bars() takes a list of {label, value}");
                bool stacked = Truthy(p.GetValueOrDefault("stack"));
                foreach (var b in bars)
                {
                    var r = Item("bars", b, needValue: !stacked);
                    if (!stacked) continue;
                    if (r.GetValueOrDefault("parts") is not List<object?> parts)
                        throw new DocError($"bars(stack: true): each item has parts: [{{label, value}}], not {Str(b)}");
                    foreach (var part in parts) Item("bars", part);
                }
                break;
            }
            case "pie":
            {
                if (p.GetValueOrDefault("items") is not List<object?> items)
                    throw new DocError("pie() takes a list of {label, value}");
                foreach (var it in items)
                {
                    double v = Num(Item("pie", it).GetValueOrDefault("value"));
                    if (v < 0) throw new DocError($"pie(): a slice cannot be less than 0, and {Str(it)} is");
                }
                if (p.GetValueOrDefault("hole") is { } hole && Num(hole) is var h && !(h >= 0 && h < 1))
                    throw new DocError($"pie(): hole is a share of the radius, from 0 up to 1, not {Str(hole)}");
                if (p.GetValueOrDefault("label") is not null && !(Num(p.GetValueOrDefault("hole")) > 0))
                    _result.Warnings.Add("pie: the label is drawn in the hole; give it one, hole: 0.6");
                break;
            }
            case "heatmap":
            {
                if (p.GetValueOrDefault("values") is not List<object?> values)
                    throw new DocError("heatmap() takes a list of numbers (null for an empty cell)");
                if (values.FirstOrDefault(v => v is not (null or double)) is { } bad)
                    throw new DocError($"heatmap(): each value is a number or null, not {Str(bad)}");
                CheckTone("heatmap", p.GetValueOrDefault("tone"));
                int rows = Count("rows", 7), columns = Count("columns", Math.Max(1, (values.Count + rows - 1) / rows));
                p["rows"] = (double)rows;
                p["columns"] = (double)columns;
                int cells = Math.Min(values.Count, rows * columns);
                if (cells < values.Count)
                    _result.Warnings.Add($"heatmap: {values.Count} values for {columns} columns of {rows}: {cells} drawn");
                if (cells > MaxCells)
                {
                    _result.Warnings.Add($"heatmap: {cells} cells, {MaxCells} drawn");
                    cells = MaxCells;
                }
                _budget.Size(cells);
                p["values"] = values.Take(cells).ToList();
                if (p.GetValueOrDefault("labels") is { } labels
                    && (labels is not Dictionary<string, object?> lr || lr.Any(kv => kv.Key is not ("x" or "y") || kv.Value is not (null or List<object?>))))
                    throw new DocError($"heatmap(): labels is {{x: [...], y: [...]}}, a label for each column and each row, not {Str(labels)}");
                break;

                int Count(string key, int otherwise)
                {
                    if (p.GetValueOrDefault(key) is not { } v) return otherwise;
                    double n = Num(v);
                    if (!(n >= 1) || n != Math.Floor(n)) throw new DocError($"heatmap(): {key} is a whole number of 1 or more, not {Str(v)}");
                    return (int)Math.Min(n, MaxCells);
                }
            }
            case "stat":
            {
                CheckTone("stat", p.GetValueOrDefault("tone"));
                if (p.GetValueOrDefault("delta") is { } delta && delta is not double)
                    throw new DocError($"stat(): delta is a number, the change in percent (12.4 is ▲ 12.4%), not {Str(delta)}");
                if (p.GetValueOrDefault("spark") is { } spark)
                {
                    if (spark is not List<object?> xs) throw new DocError($"stat(): spark is a list of numbers, not {Str(spark)}");
                    int n = Math.Min(xs.Count, MaxPoints);
                    _budget.Size(n);
                    p["spark"] = xs.Take(n).Select(x => (object?)Num(x)).ToList();
                }
                break;
            }
            case "line":
                Dash(node);
                break;
            case "arc":
            {
                foreach (var k in new[] { "cx", "cy", "r" })
                    if (!IsLength(p.GetValueOrDefault(k))) throw new DocError($"arc(): {k} is a number (or w, h), not {Str(p.GetValueOrDefault(k))}");
                foreach (var k in new[] { "from", "to" })
                    if (p.GetValueOrDefault(k) is not double) throw new DocError($"arc(): {k} is a number of turns (0 is the top, 0.25 the right), not {Str(p.GetValueOrDefault(k))}");
                if (p.GetValueOrDefault("cap") is { } cap && Str(cap) is not ("butt" or "round" or "square"))
                    throw new DocError($"arc(): cap is \"butt\", \"round\" or \"square\", not {Str(cap)}");
                break;
            }
            case "path":
            {
                if (p.GetValueOrDefault("points") is not List<object?> pts || pts.Count < 2)
                    throw new DocError("path() takes a list of two or more points, each [x, y]");
                if (pts.FirstOrDefault(pt => pt is not List<object?> { Count: 2 } xy || !IsLength(xy[0]) || !IsLength(xy[1])) is { } bad)
                    throw new DocError($"path(): each point is [x, y], numbers (or w, h), not {Str(bad)}");
                if (pts.Count > MaxPoints)
                {
                    _result.Warnings.Add($"path: {pts.Count} points, {MaxPoints} drawn");
                    p["points"] = pts.Take(MaxPoints).ToList();
                }
                _budget.Size(2L * Math.Min(pts.Count, MaxPoints));
                if (p.GetValueOrDefault("arrow") is { } arrow && Str(arrow) is not ("end" or "start" or "both"))
                    throw new DocError($"path(): arrow is \"end\", \"start\" or \"both\", not {Str(arrow)}");
                Dash(node);
                break;
            }
        }
    }

    private static void Dash(FrameNode node)
    {
        if (node.Props.GetValueOrDefault("dash") is not { } dash) return;
        if (dash is not List<object?> { Count: 2 } d || d.Any(x => x is not double n || !(n > 0)))
            throw new DocError($"{node.Type}(): dash is [on, off], two lengths in px above 0, not {Str(dash)}");
    }
}
