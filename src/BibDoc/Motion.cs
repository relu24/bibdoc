using static BibDoc.Values;

namespace BibDoc;

/// <summary>
/// Motion (docs/reference.md, Motion): what a box, a shape or a chart says about how the renderer
/// moves it between frames. The program says where things are each frame; the renderer eases
/// between them, so none of this costs a step or changes what a frame holds. Checked here, and
/// <c>animate:</c> made plain for a renderer: <c>{ms, ease}</c>, or left out when it is off.
/// </summary>
public sealed partial class Interpreter
{
    public const double DefaultMs = 300, MaxMs = 10_000;
    public static readonly string[] Eases = ["out", "in-out", "linear", "spring"];
    public static readonly string[] Appears = ["fade", "pop", "slide-up", "slide-down", "slide-left", "slide-right"];

    // The shapes of a layer that ease: their numbers and their colours.
    private static readonly HashSet<string> Shapes = ["rect", "circle", "line", "label", "arc", "path"];

    private void CheckMotion(FrameNode node)
    {
        var p = node.Props;
        string type = node.Type;
        if (p.TryGetValue("animate", out var animate))
        {
            if (type is not ("box" or "bars" or "pie" or "plot") && !Shapes.Contains(type)) return;
            // Off is left out, except on a chart, which eases unless told not to.
            p["animate"] = Animate(type, animate);
            if (p["animate"] is null)
            {
                if (type is "bars" or "pie" or "plot") p["animate"] = false;
                else p.Remove("animate");
            }
        }
        if (type != "box") return;
        if (p.GetValueOrDefault("appear") is { } appear && !Appears.Contains(Str(appear)))
            throw new DocError($"box(): appear is {string.Join(", ", Appears.Select(a => $"\"{a}\""))}, not {Str(appear)}");
        if (p.GetValueOrDefault("at") is { } at
            && (at is not List<object?> { Count: 2 } xy || xy[0] is not double || xy[1] is not double))
            throw new DocError($"box(): at is [x, y], px from the parent's top left corner, not {Str(at)}");
        if (p.GetValueOrDefault("key") is { } key && key is not (string or double))
            throw new DocError($"box(): key is a text or a number that names the box across frames, not {Str(key)}");
        foreach (var once in new[] { "turn", "shake", "pulse" })
            if (p.GetValueOrDefault(once) is Callable)
                throw new DocError($"box(): {once} is a value; the box {(once == "turn" ? "turns over" : once == "shake" ? "shakes" : "pulses")} when it changes");
    }

    // animate: true, a number of ms, or {ms, ease}; false or null is none. Charts animate unless told not to.
    private static Dictionary<string, object?>? Animate(string type, object? v)
    {
        switch (v)
        {
            case null or false: return null;
            case true: return Motion(DefaultMs, "out");
            case double ms: return Motion(Ms(type, ms), "out");
            case Dictionary<string, object?> r:
            {
                if (r.Keys.FirstOrDefault(k => k is not ("ms" or "ease")) is { } other)
                    throw new DocError($"{type}(): animate is {{ms, ease}}, and has no {other}");
                double ms = r.GetValueOrDefault("ms") is { } m ? m is double d ? Ms(type, d) : throw new DocError($"{type}(): animate's ms is a number, not {Str(m)}") : DefaultMs;
                string ease = r.GetValueOrDefault("ease") is { } e ? Str(e) : "out";
                if (!Eases.Contains(ease))
                    throw new DocError($"{type}(): animate's ease is {string.Join(", ", Eases.Select(x => $"\"{x}\""))}, not {Str(r.GetValueOrDefault("ease"))}");
                return Motion(ms, ease);
            }
            default:
                throw new DocError($"{type}(): animate is true, a time in ms (animate: 300) or {{ms: 300, ease: \"spring\"}}, not {Str(v)}");
        }

        static Dictionary<string, object?> Motion(double ms, string ease) => new() { ["ms"] = ms, ["ease"] = ease };
        static double Ms(string type, double ms) => ms > 0 && ms <= MaxMs ? ms
            : throw new DocError($"{type}(): animate takes a time in ms above 0 and up to {MaxMs:0}, not {Plain(ms)}");
    }

    private static string Plain(double d) => d.ToString(System.Globalization.CultureInfo.InvariantCulture);
}
