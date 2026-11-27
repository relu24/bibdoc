using System.Globalization;

namespace BibDoc;

/// <summary>
/// What a reader did, that a document may answer by setting its state or reaching outside:
/// the run of an event is the only one in which <c>set</c>, <c>call</c>, <c>send</c> and <c>respond</c> run.
/// <list type="bullet">
/// <item><c>click</c>: a button (Target its key) or a box with an id (Target the id) was clicked</item>
/// <item><c>rclick</c>: a box was clicked with the other button</item>
/// <item><c>press</c>, <c>drag</c>, <c>release</c>: the pointer went down on a box, moved held, came up;
/// X, Y where it is in the box, Dx, Dy how far it has come since it went down</item>
/// <item><c>key</c>: a key the document asked for (Target as <see cref="DocEvent.KeyName"/> writes it)</item>
/// <item><c>change</c>: the reader changed an input (Target its key)</item>
/// <item><c>alarm</c>: a time an alarm() named came (Target that time, in seconds, as written by <see cref="DocEvent.AlarmName"/>)</item>
/// </list>
/// </summary>
public sealed record DocEvent(string Kind, string Target, double X = 0, double Y = 0, double Dx = 0, double Dy = 0)
{
    /// <summary>
    /// The boxes with an id around <see cref="Target"/>, innermost first, and where the target sits in each:
    /// a pointer event reaches them too, as it would in a page, with X and Y in their own terms.
    /// </summary>
    public IReadOnlyList<(string Id, double Left, double Top)> Around { get; init; } = [];

    /// <summary>Whether this pointer event reaches the box <paramref name="id"/>, and where it is in that box.</summary>
    public bool Reaches(string id, out double x, out double y)
    {
        (x, y) = (X, Y);
        if (Target == id) return true;
        foreach (var (around, left, top) in Around)
            if (around == id) { (x, y) = (X + left, Y + top); return true; }
        return false;
    }

    public static DocEvent Click(string key) => new("click", key);

    private static readonly Dictionary<string, string> Aliases = new()
    {
        ["arrowleft"] = "left", ["arrowright"] = "right", ["arrowup"] = "up", ["arrowdown"] = "down",
        ["esc"] = "escape", ["return"] = "enter", ["del"] = "delete", [" "] = "space", ["spacebar"] = "space",
        ["control"] = "ctrl", ["cmd"] = "ctrl", ["meta"] = "ctrl", ["option"] = "alt",
    };

    /// <summary>
    /// A key as one name, whoever wrote it: lower case, its modifiers first in the order ctrl, alt,
    /// shift and joined by +: "Ctrl+Z", "z+ctrl" and "control+z" are "ctrl+z"; "ArrowLeft" is "left".
    /// </summary>
    public static string KeyName(string written)
    {
        var parts = written.Length == 1 ? [written] : written.Split('+', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries);
        if (parts.Length == 0) return written == "+" ? "+" : "";
        var mods = new HashSet<string>();
        string key = "";
        foreach (var p in parts)
        {
            string n = p.Length == 1 ? p.ToLowerInvariant() : p.ToLowerInvariant().Replace(" ", "");
            n = Aliases.GetValueOrDefault(n, n);
            if (n is "ctrl" or "alt" or "shift") mods.Add(n);
            else key = n;
        }
        var order = new[] { "ctrl", "alt", "shift" }.Where(mods.Contains);
        return string.Join("+", order.Append(key == "" ? mods.Last() : key));
    }

    public static string AlarmName(double at) => at.ToString("R", CultureInfo.InvariantCulture);
}

/// <summary>
/// What the host knows that a run reads: the time, which boxes the pointer is over, and the width it draws at. A run
/// reads them as given, so a frame is the same however often it is drawn.
/// </summary>
public sealed class HostNow
{
    /// <summary>Now, as the reader's clock has it.</summary>
    public DateTimeOffset Now { get; set; } = DateTimeOffset.Now;
    /// <summary>The ids of the boxes the pointer is over, innermost and outer alike.</summary>
    public IReadOnlySet<string> Hovered { get; set; } = new HashSet<string>();

    /// <summary>
    /// The width in px a bib block is drawn at (the reading column, a plugin's canvas), as the host
    /// lays it out: a document reads it as <c>page.width</c>. A host that says nothing is
    /// <see cref="DefaultWidth"/>, bibmd's column at its widest.
    /// </summary>
    public double Width { get; set; } = DefaultWidth;

    /// <summary>The width a run reads when the host gives none: bibmd's reading column less its padding.</summary>
    public const double DefaultWidth = 732;
}
