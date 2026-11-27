using System.Text;
using static BibDoc.Values;

namespace BibDoc;

/// <summary>
/// One widget as a frame drew it: its type, its props, and (for containers)
/// what it holds. <see cref="Key"/> identifies an input or a button across
/// frames: an input by its label (or id), a button by its label and how many
/// buttons with that label came before it.
/// </summary>
public sealed class FrameNode(string type)
{
    public string Type { get; } = type;
    public Dictionary<string, object?> Props { get; } = [];
    public List<FrameNode> Children { get; } = [];
    public string? Key { get; set; }

    public string? Text(string prop) => Props.TryGetValue(prop, out var v) && v is not null ? Str(v) : null;

    /// <summary>This node as JSON: the archived and compared form of a frame. Null props are left out.</summary>
    public void WriteJson(StringBuilder sb)
    {
        sb.Append("{\"type\":");
        Values.WriteJson(sb, Type);
        foreach (var (k, v) in Props)
        {
            if (v is null) continue;
            sb.Append(',');
            Values.WriteJson(sb, k);
            sb.Append(':');
            Values.WriteJson(sb, Clean(v));
        }
        if (Key is not null) { sb.Append(",\"_key\":"); Values.WriteJson(sb, Key); }
        sb.Append(",\"children\":[");
        for (int i = 0; i < Children.Count; i++) { if (i > 0) sb.Append(','); Children[i].WriteJson(sb); }
        sb.Append("]}");
    }

    public static object? Clean(object? v)
    {
        int left = Values.ReadLimit;
        return Clean(v, ref left);
    }

    // Past ReadLimit values, the rest is left as it is: a list that holds itself many times over is not copied out.
    private static object? Clean(object? v, ref int left)
    {
        if (--left < 0) return v;
        switch (v)
        {
            case Dictionary<string, object?> o:
            {
                var clean = new Dictionary<string, object?>();
                foreach (var (k, x) in o) if (x is not null) clean[k] = Clean(x, ref left);
                return clean;
            }
            case List<object?> xs:
            {
                var clean = new List<object?>(xs.Count);
                foreach (var x in xs) clean.Add(Clean(x, ref left));
                return clean;
            }
            default: return v;
        }
    }
}

/// <summary>What a click asked the world to do: call a tool, send a message, or respond with fields.</summary>
public sealed record Effect(string Kind, string? Tool, object? Payload)
{
    public void WriteJson(StringBuilder sb)
    {
        sb.Append("{\"kind\":"); Values.WriteJson(sb, Kind);
        if (Kind == "call") { sb.Append(",\"tool\":"); Values.WriteJson(sb, Tool); sb.Append(",\"args\":"); }
        else if (Kind is "send" or "copy") sb.Append(",\"text\":");
        else if (Kind == "download") { sb.Append(",\"name\":"); Values.WriteJson(sb, Tool); sb.Append(",\"text\":"); }
        else sb.Append(",\"fields\":");
        Values.WriteJson(sb, FrameNode.Clean(Payload));
        sb.Append('}');
    }

    /// <summary>In words, for a person: what the document would have done.</summary>
    public string Describe()
    {
        var sb = new StringBuilder();
        Values.WriteJson(sb, FrameNode.Clean(Payload));
        return Kind switch
        {
            "call" => $"call {Tool} {sb}",
            "send" => $"send “{Str(Payload)}”",
            "copy" => $"copy “{Str(Payload)}”",
            "download" => $"save {Tool}",
            _ => $"respond {sb}",
        };
    }
}

/// <summary>A frame: what each block drew, what a click did, and what went wrong where.</summary>
public sealed class FrameResult
{
    public required List<FrameNode>[] Blocks { get; init; }
    public required DocError?[] Errors { get; init; }
    public List<Effect> Effects { get; } = [];
    /// <summary>The states a click's run set, by name: the document changing itself, which the session keeps.</summary>
    public Dictionary<string, object?> Sets { get; } = [];
    public List<string> Warnings { get; } = [];
    /// <summary>The keys the document asked for this run (key() and button(key:)), as <see cref="DocEvent.KeyName"/> writes them: a host gives these to the document, and keeps the rest.</summary>
    public HashSet<string> Keys { get; } = [];
    /// <summary>How often, in seconds, the document read the clock to be told: the host draws again at least that often. Null when it did not read it.</summary>
    public double? Every { get; set; }
    /// <summary>The times, in seconds since 1970, that alarm() asked to be told of: a host fires each once when it comes.</summary>
    public List<double> Alarms { get; } = [];
    /// <summary>The steps the run took, of <see cref="Budget.Limit"/>.</summary>
    public int Steps { get; set; }
    /// <summary>The values the run built and went through, of <see cref="Budget.SizeLimit"/>.</summary>
    public long Size { get; set; }
}

/// <summary>
/// Runs a document's blocks, in order, as one program over one scope: a frame
/// to draw, or (with a click) the effects that click causes.
/// </summary>
public sealed partial class Interpreter
{
    // name -> positional props, in order
    public static readonly Dictionary<string, string[]> Signatures = new()
    {
        ["text"] = ["text"], ["heading"] = ["text"], ["markdown"] = ["text"], ["badge"] = ["text"],
        ["card"] = ["title"], ["section"] = ["title"], ["row"] = [], ["column"] = [], ["divider"] = [],
        ["stat"] = ["label", "value"], ["progress"] = ["label", "value"], ["kv"] = ["items"],
        ["table"] = ["columns", "rows"], ["list"] = ["label"], ["item"] = ["id", "title"],
        ["button"] = ["label"], ["choice"] = ["label", "options"], ["slider"] = ["label", "min", "max"],
        ["input"] = ["label"], ["toggle"] = ["label"], ["colour"] = ["label"], ["checklist"] = ["label", "options"],
        ["grid"] = [], ["steps"] = [], ["step"] = ["n", "title"], ["chips"] = ["items"],
        ["tabs"] = ["label"], ["tab"] = ["title"],
        // charts (docs/charts.md)
        ["plot"] = [], ["series"] = ["label", "xs", "ys"], ["dots"] = ["label", "xs", "ys"], ["rule"] = [],
        ["point"] = ["x", "y"], ["bars"] = ["items"], ["pie"] = ["items"], ["heatmap"] = ["values"],
        // primitives (docs/two-layers.md)
        ["box"] = [], ["layer"] = [], ["draw"] = ["width", "height"],
        ["line"] = ["x1", "y1", "x2", "y2"], ["rect"] = ["x", "y", "w", "h"], ["circle"] = ["cx", "cy", "r"], ["label"] = ["x", "y", "text"],
        ["arc"] = ["cx", "cy", "r", "from", "to"], ["path"] = ["points"],
    };

    public static readonly Dictionary<string, HashSet<string>> Props = new()
    {
        ["text"] = ["text", "tone", "size", "weight", "face", "color", "wrap", "align", "caps", "width"], ["heading"] = ["text"], ["markdown"] = ["text"], ["badge"] = ["text", "tone"],
        ["card"] = ["title", "subtitle", "icon", "tone", "badge", "badgeTone", "footer"], ["section"] = ["title"],
        ["row"] = ["gap", "fit"], ["column"] = ["gap"], ["divider"] = [],
        ["grid"] = ["columns", "gap"], ["steps"] = [], ["step"] = ["n", "title", "status", "tone", "who", "phase"],
        ["chips"] = ["items", "tone"],
        ["box"] = ["dir", "gap", "padding", "width", "height", "align", "justify", "wrap", "background", "border",
            "borderColor", "radius", "opacity", "shadow", "hover", "at", "scroll", "id", "component", "columns", "tip",
            "animate", "appear", "turn", "shake", "pulse", "key", "minWidth"],
        ["layer"] = [], ["draw"] = ["width", "height"],
        ["line"] = ["x1", "y1", "x2", "y2", "color", "width", "dash", "animate"],
        ["arc"] = ["cx", "cy", "r", "from", "to", "color", "width", "cap", "animate"],
        ["path"] = ["points", "color", "width", "fill", "closed", "arrow", "dash", "animate"],
        ["rect"] = ["x", "y", "w", "h", "fill", "color", "width", "radius", "animate"],
        ["circle"] = ["cx", "cy", "r", "fill", "color", "width", "animate"],
        ["label"] = ["x", "y", "text", "size", "color", "align", "weight", "animate"],
        ["stat"] = ["label", "value", "unit", "tone", "delta", "spark"], ["progress"] = ["label", "value", "max"],
        ["kv"] = ["items"], ["table"] = ["id", "columns", "rows", "widths", "align", "sort", "page", "height"],
        ["list"] = ["id", "label", "selectable"], ["item"] = ["id", "title", "subtitle", "badge", "tone"],
        ["button"] = ["label", "style", "disabled", "key", "id"],
        ["choice"] = ["id", "label", "options", "value", "style"],
        ["tabs"] = ["id", "label", "value"], ["tab"] = ["title"],
        ["plot"] = ["x", "y", "height", "xLabel", "yLabel", "log", "animate"],
        ["series"] = ["label", "xs", "ys", "tone", "fill", "width", "stack"], ["dots"] = ["label", "xs", "ys", "tone", "r"],
        ["rule"] = ["x", "y", "label", "tone"], ["point"] = ["x", "y", "label", "tone"],
        ["bars"] = ["items", "unit", "max", "dir", "height", "stack", "animate"],
        ["pie"] = ["items", "hole", "height", "label", "unit", "animate"],
        ["heatmap"] = ["values", "columns", "rows", "tone", "max", "labels", "gap"], ["slider"] = ["id", "label", "min", "max", "value", "step"],
        ["input"] = ["id", "label", "value", "multiline", "placeholder"], ["toggle"] = ["id", "label", "value"],
        ["checklist"] = ["id", "label", "options", "value"],
        ["colour"] = ["id", "label", "value", "swatches"],
    };

    public static readonly HashSet<string> Containers = ["card", "section", "row", "column", "list", "grid", "steps", "step", "box", "layer", "draw", "tabs", "tab", "plot"];
    public static readonly HashSet<string> Inputs = ["choice", "slider", "input", "toggle", "checklist", "colour"];
    // Names a document writes as values: tones and colour roles, and the style table's words.
    private static readonly string[] Names =
    [
        "neutral", "muted", "success", "warning", "danger", "accent", "primary", "ghost",
        "ink", "faint", "surface", "raised", "border", "start", "center", "end",
        "between", "fill", "fit", "body", "display", "mono", "bold", "italic", "regular",
        "low", "high", "sm", "md", "lg", "xl", "segmented",
    ];

    private readonly IReadOnlyList<IReadOnlyList<Stmt>?> _blocks;
    private readonly IReadOnlyList<string> _sources;
    private readonly DocError?[] _parseErrors;

    private readonly Budget _budget = new();
    private readonly Evaluator _ev;

    // per run
    private IReadOnlyDictionary<string, object?> _state = new Dictionary<string, object?>();
    private DocEvent? _event;
    private HostNow _host = new();
    private readonly HashSet<string> _boxIds = [];
    private FrameResult _result = null!;
    private List<List<FrameNode>> _stack = [];
    private readonly List<Tabbed> _tabs = [];   // the tabs being drawn, innermost last
    private int _plots;                          // plots being drawn: what goes in one needs one around it
    public const int MaxPoints = 2000;           // a series' points, at most

    // A tabs container while its block runs: the title of the tab that shows.
    private sealed class Tabbed { public string? Active; }
    private readonly Dictionary<string, int> _occurrences = [];
    private readonly Dictionary<string, string> _inputs = [];   // this run's input keys, and the label each came from
    private readonly HashSet<string> _calling = [];
    // The block each running fn of the document's was called with (null for a plain call), and
    // the one about to be handed to the next: slot() draws the innermost.
    private readonly List<(IReadOnlyList<Stmt> Block, Scope Scope)?> _slots = [];
    private (IReadOnlyList<Stmt> Block, Scope Scope)? _given;
    private string _source = "";

    // A host that lets nothing out of a document: call, send and respond are errors.
    private readonly bool _contained;

    /// <summary>
    /// A document's blocks, parsed. A block that does not parse keeps its error and draws nothing.
    /// <paramref name="contained"/>: nothing the document does reaches outside it, so a click
    /// can only set() its own state.
    /// </summary>
    public Interpreter(IReadOnlyList<string> sources, bool contained = false)
    {
        _contained = contained;
        _ev = new Evaluator(_budget);
        _sources = sources;
        var blocks = new List<IReadOnlyList<Stmt>?>();
        _parseErrors = new DocError?[sources.Count];
        for (int i = 0; i < sources.Count; i++)
        {
            try { blocks.Add(Parser.ParseProgram(sources[i])); }
            catch (DocError e) { blocks.Add(null); _parseErrors[i] = e; }
        }
        _blocks = blocks;
        for (int i = 0; i < _blocks.Count; i++)
            if (_blocks[i] is { } stmts) Lint(stmts, i);
    }

    // What parses but is likely not what was meant, found without running it.
    private readonly List<string> _lint = [];

    private void Lint(IReadOnlyList<Stmt> stmts, int block)
    {
        foreach (var st in stmts)
        {
            // A line that starts with - does not continue the one above: `let c = a\n  - b` is c = a, then -b.
            if (st is DoStmt { Value: Neg, Block: null })
                _lint.Add($"block {block + 1}, {Lexer.LineCol(_sources[block], st.Pos)}: a line that starts with - is a statement of its own, not part of the line above; end that line with the - instead");
            // A fn named as a widget hides it: its calls fail at the widget's arguments, far from the cause.
            if (st is FnStmt { Name: var fnName } && (Signatures.ContainsKey(fnName) || fnName is "key" or "clock" or "alarm" or "changed" or "state" or "set" or "value"))
                _lint.Add($"block {block + 1}, {Lexer.LineCol(_sources[block], st.Pos)}: fn {fnName} hides the widget {fnName}(); give it another name");
            IReadOnlyList<Stmt>?[] inner = st switch
            {
                LetStmt l => [l.Block],
                DoStmt d => [d.Block],
                FnStmt f => [f.Body],
                IfStmt i => [i.Then, i.Else],
                ForStmt f => [f.Body],
                _ => [],
            };
            foreach (var b in inner) if (b is not null) Lint(b, block);
        }
    }

    public int BlockCount => _blocks.Count;

    /// <summary>The effects that reach outside a document.</summary>
    public static readonly string[] Outward = ["call", "send", "respond"];

    /// <summary>
    /// Where a document reaches outside itself, found without running it: each call of
    /// call(), send() or respond(), as "block N, line L: name()". Empty for a document a
    /// contained host can draw; an error in a block that does not run would otherwise
    /// only show once a reader clicked.
    /// </summary>
    public static List<string> ReachesOutside(IReadOnlyList<string> sources)
    {
        var found = new List<string>();
        for (int b = 0; b < sources.Count; b++)
        {
            List<Tok> toks;
            try { toks = Lexer.Tokenize(sources[b]); }
            catch (DocError) { continue; }
            for (int i = 0; i + 1 < toks.Count; i++)
            {
                if (toks[i].Kind != TokKind.Name || !Outward.Contains(toks[i].Value) || !toks[i + 1].Is("(")) continue;
                if (i > 0 && (toks[i - 1].Is(".") || toks[i - 1].Is("?."))) continue;   // a record's field, not the effect
                found.Add($"block {b + 1}, {Lexer.LineCol(sources[b], toks[i].Pos)}: {toks[i].Value}()");
            }
        }
        return found;
    }

    public static string Norm(object? s)
    {
        var sb = new StringBuilder();
        foreach (char c in Str(s).ToLowerInvariant()) if (char.IsAsciiLetterOrDigit(c)) sb.Append(c);
        return sb.ToString();
    }

    /// <summary>
    /// Runs the whole document once. With <paramref name="clicked"/> (a button's
    /// key) this is the click's run: that button returns clicked, and the effects
    /// it reaches are recorded. Without, effects are an error.
    /// </summary>
    public FrameResult Run(object? data, IReadOnlyDictionary<string, object?> state, string? clicked = null) =>
        Run(data, state, clicked is null ? null : DocEvent.Click(clicked), null);

    /// <summary>
    /// Runs the whole document once, as <paramref name="host"/> has the time and the pointer. With
    /// <paramref name="ev"/> this is that event's run: what it answers to returns true, and the effects
    /// and states it reaches are recorded. Without, effects are an error.
    /// </summary>
    public FrameResult Run(object? data, IReadOnlyDictionary<string, object?> state, DocEvent? ev, HostNow? host)
    {
        _budget.Reset();
        _state = state;
        _event = ev;
        _host = host ?? new HostNow();
        _boxIds.Clear();
        _occurrences.Clear();
        _inputs.Clear();
        _tabs.Clear();
        _plots = 0;
        _calling.Clear();
        _slots.Clear();
        _given = null;
        _result = new FrameResult
        {
            Blocks = Enumerable.Range(0, _blocks.Count).Select(_ => new List<FrameNode>()).ToArray(),
            Errors = (DocError?[])_parseErrors.Clone(),
        };
        _result.Warnings.AddRange(_lint);
        var root = new Scope(null, _ev.Builtins());
        // page: what the host knows of where the document is drawn. page.width is the px width a bib block is
        // drawn at; the host gives it before the run, and runs again when it changes.
        // page.fontSize is the px size of the body text, as the host draws it; it too is given before the run.
        var page = new Dictionary<string, object?> { ["width"] = _host.Width, ["fontSize"] = _host.FontSize };
        var vars = new Dictionary<string, object?> { ["data"] = data, ["page"] = page };
        foreach (var (k, v) in Widgets()) vars[k] = v;
        var scope = root.Child(vars);
        for (int i = 0; i < _blocks.Count; i++)
        {
            if (_blocks[i] is not { } stmts) continue;
            _stack = [_result.Blocks[i]];
            _source = _sources[i];
            // A block that fails gives back the steps and size it spent: the next one starts
            // with what this one started with, so a runaway block fails alone.
            var mark = _budget.Mark();
            try { Block(stmts, scope); }
            catch (DocError e) { _result.Errors[i] = e; _budget.Restore(mark); }
            catch (ReturnSignal) { _result.Errors[i] = new DocError("return outside fn"); _budget.Restore(mark); }
        }
        _result.Steps = _budget.Used;
        _result.Size = _budget.Sized;
        return _result;
    }

    // ── widgets, as functions the evaluator can call ──

    private Dictionary<string, object?> Widgets()
    {
        var env = new Dictionary<string, object?>();
        foreach (var t in Signatures.Keys)
        {
            string type = t;
            env[type] = new NamedBuiltin((args, named) => Draw(type, args, named, null));
        }
        env["color"] = env["colour"];
        env["call"] = new NamedBuiltin((args, named) =>
        {
            NeedEvent("call");
            Contained("call");
            object? payload = args.Count > 1 ? args[1] : named.ToDictionary(kv => kv.Key, kv => kv.Value);
            _result.Effects.Add(new Effect("call", Str(args.ElementAtOrDefault(0)), payload));
            return null;
        });
        env["send"] = new NamedBuiltin((args, _) =>
        {
            NeedEvent("send");
            Contained("send");
            _result.Effects.Add(new Effect("send", null, Str(args.ElementAtOrDefault(0))));
            return null;
        });
        env["respond"] = new NamedBuiltin((args, named) =>
        {
            NeedEvent("respond");
            Contained("respond");
            object? payload = args.Count > 0 ? args[0] : named.ToDictionary(kv => kv.Key, kv => kv.Value);
            _result.Effects.Add(new Effect("respond", null, payload));
            return null;
        });
        // The reader's own: put text on the clipboard, or save it as a file. Nothing leaves the reader's
        // machine, so a contained document may do both.
        env["copy"] = new Builtin(args =>
        {
            NeedEvent("copy");
            _result.Effects.Add(new Effect("copy", null, Str(args.ElementAtOrDefault(0))));
            return null;
        });
        env["download"] = new Builtin(args =>
        {
            NeedEvent("download");
            string name = Str(args.ElementAtOrDefault(0));
            if (name.Length == 0 || name.IndexOfAny(['/', '\\']) >= 0 || name.StartsWith('.'))
                throw new DocError($"download() takes a file name, without folders: '{name}'");
            _result.Effects.Add(new Effect("download", name, Str(args.ElementAtOrDefault(1))));
            return null;
        }, 2);
        // State (docs/two-layers.md): named values the document keeps, set only by an event.
        // An input's value is the state named by its key, so value() reads one not drawn.
        env["state"] = new Builtin(args =>
            _state.TryGetValue(Norm(args.ElementAtOrDefault(0)), out var v) ? v : args.ElementAtOrDefault(1), 2);
        env["value"] = new Builtin(args =>
            _state.TryGetValue(Norm(args.ElementAtOrDefault(0)), out var v) && v is not null ? v : args.ElementAtOrDefault(1), 2);
        env["set"] = new Builtin(args =>
        {
            NeedEvent("set");
            _result.Sets[Norm(args.ElementAtOrDefault(0))] = args.ElementAtOrDefault(1);
            return null;
        }, 2);
        // Events beside a click (docs/reference.md, Events): each true only in the run of its event.
        env["key"] = new Builtin(args =>
        {
            string name = DocEvent.KeyName(Str(args.ElementAtOrDefault(0)));
            if (name == "") throw new DocError("key() takes the name of a key: \"space\", \"left\", \"k\", \"ctrl+z\"");
            _result.Keys.Add(name);
            return new Dictionary<string, object?> { ["pressed"] = _event is { Kind: "key" } e && e.Target == name };
        });
        env["changed"] = new Builtin(args => _event is { Kind: "change" } e && e.Target == Norm(args.ElementAtOrDefault(0)));
        env["clock"] = new NamedBuiltin((args, named) =>
        {
            double every = named.TryGetValue("every", out var ev) && ev is double d ? d : 1;
            if (!(every >= 0.016)) throw new DocError("clock(every:) takes seconds, at least 0.016 (sixty a second)");
            _result.Every = Math.Min(_result.Every ?? every, every);
            return _host.Now.ToUnixTimeMilliseconds() / 1000.0;
        });
        // How the host draws a text, from its fonts: as fixed within a run as page.width.
        env["measureText"] = new NamedBuiltin((args, named) =>
        {
            if (args.ElementAtOrDefault(0) is null) throw new DocError("measureText() takes a text: measureText(\"Kick-off\", size: sm, width: 120)");
            string text = Str(args[0]);
            _budget.Steps(1 + text.Length / 16);
            double? width = named.GetValueOrDefault("width") switch
            {
                null => null,
                double d when d > 0 => d,
                _ => throw new DocError("measureText(width:) takes px, more than 0"),
            };
            var spec = new TextMeasure.Spec(text, named.GetValueOrDefault("size"), named.GetValueOrDefault("weight") is { } w ? Str(w) : null,
                named.GetValueOrDefault("face") is { } f ? Str(f) : null, width);
            var r = _host.MeasureText?.Invoke(spec) ?? TextMeasure.Estimate(spec, _host.FontSize);
            return new Dictionary<string, object?> { ["width"] = r.Width, ["height"] = r.Height, ["lines"] = (double)r.Lines };
        });
        env["today"] = new Builtin(_ => _host.Now.ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture), 0);
        env["alarm"] = new Builtin(args =>
        {
            if (args.ElementAtOrDefault(0) is not double at)
                return new Dictionary<string, object?> { ["rang"] = false };   // alarm(null): none set
            _result.Alarms.Add(at);
            return new Dictionary<string, object?> { ["rang"] = _event is { Kind: "alarm" } e && e.Target == DocEvent.AlarmName(at) };
        });
        foreach (var n in Names) env[n] = n;
        env["slot"] = new NamedBuiltin((args, _) =>
        {
            if (_slots.Count == 0 || _slots[^1] is not { } slot) return null;
            _slots.Add(null);   // the caller's block runs as the caller: no slot of its own
            try { Block(slot.Block, slot.Scope.Child(new() { ["it"] = args.ElementAtOrDefault(0) })); }
            finally { _slots.RemoveAt(_slots.Count - 1); }
            return null;
        });
        return env;
    }

    private void NeedEvent(string kind)
    {
        if (_event is null)
            throw new EffectOutsideEvent($"{kind}() ran while drawing; effects belong inside `if button(...).clicked {{ }}`");
    }

    private void Contained(string kind)
    {
        if (_contained)
            throw new DocError($"{kind}() reaches outside the document, and this one may not; a button here can set() the document's own state");
    }

    // A series' xs and ys as numbers, as many as both have (and MaxPoints at most). A point that
    // is not a number (NaN, infinite) is kept: the renderer breaks the line there.
    private void Points(FrameNode node)
    {
        if (node.Props.GetValueOrDefault("xs") is not List<object?> xs || node.Props.GetValueOrDefault("ys") is not List<object?> ys)
            throw new DocError($"{node.Type}() takes two lists of numbers, xs and ys");
        int n = Math.Min(xs.Count, ys.Count);
        if (xs.Count != ys.Count)
            _result.Warnings.Add($"{node.Type}: xs has {xs.Count} numbers and ys {ys.Count}: {n} points drawn");
        if (n > MaxPoints)
        {
            _result.Warnings.Add($"{node.Type}: {n} points, {MaxPoints} drawn");
            n = MaxPoints;
        }
        _budget.Size(2L * n);
        node.Props["xs"] = xs.Take(n).Select(x => (object?)Num(x)).ToList();
        node.Props["ys"] = ys.Take(n).Select(y => (object?)Num(y)).ToList();
    }

    private static object? InputDefault(string type, Dictionary<string, object?> props)
    {
        if (props.TryGetValue("value", out var v) && v is not null) return v;
        return type switch
        {
            "choice" => props.GetValueOrDefault("options") is List<object?> { Count: > 0 } opts ? opts[0] : null,
            "slider" => props.TryGetValue("min", out var min) ? min : 0d,
            "input" => "",
            "toggle" => false,
            "checklist" => new List<object?>(),
            "colour" => "#000000",
            _ => null,
        };
    }

    private object? Draw(string type, IReadOnlyList<object?> args, IReadOnlyDictionary<string, object?> named, Action? block)
    {
        var names = Signatures[type];
        if (args.Count > names.Length)
            throw new DocError($"{type}() takes {names.Length} positional argument(s): {(names.Length == 0 ? "none" : string.Join(", ", names))}");
        var node = new FrameNode(type);
        for (int i = 0; i < args.Count; i++) node.Props[names[i]] = args[i];
        foreach (var (k, v) in named)
        {
            if (!Props[type].Contains(k)) _result.Warnings.Add($"{type}: unknown argument '{k}'");
            node.Props[k] = v;
        }

        object? ret = null;
        bool sorted = type == "table" && (Truthy(node.Props.GetValueOrDefault("sort")) || node.Props.GetValueOrDefault("page") is double);
        if (Inputs.Contains(type) || type is "list" or "tabs" || sorted && node.Props.ContainsKey("id"))
        {
            // Labels are told apart without case, spaces or punctuation: two that differ only so are one input.
            string called = Str(node.Props.GetValueOrDefault("id") ?? node.Props.GetValueOrDefault("label"));
            string key = Norm(called);
            if (_inputs.TryGetValue(key, out var first))
                _result.Warnings.Add($"{type}: '{called}' is the same input as '{first}' (labels are compared without case, spaces or punctuation): give one an id:");
            else _inputs[key] = called;
        }
        if (Inputs.Contains(type))
        {
            node.Key = Norm(node.Props.GetValueOrDefault("id") ?? node.Props.GetValueOrDefault("label"));
            var value = _state.TryGetValue(node.Key, out var st) ? st : InputDefault(type, node.Props);
            node.Props["value"] = value;
            ret = value;
        }
        else if (type == "list")
        {
            node.Key = Norm(node.Props.GetValueOrDefault("id") ?? node.Props.GetValueOrDefault("label"));
            var selected = _state.TryGetValue(node.Key, out var st) ? st : new List<object?>();
            node.Props["selected"] = selected;
            ret = new Dictionary<string, object?> { ["selected"] = selected };
        }
        else if (type == "button")
        {
            // A button is told apart by its id, or its label and how many of that label came before it.
            string k = Norm(node.Props.GetValueOrDefault("id") ?? node.Props.GetValueOrDefault("label"));
            int n = _occurrences.GetValueOrDefault(k);
            _occurrences[k] = n + 1;
            node.Key = $"{k}#{n}";
            bool disabled = Truthy(node.Props.GetValueOrDefault("disabled"));
            string? keyName = node.Props.GetValueOrDefault("key") is { } kk ? DocEvent.KeyName(Str(kk)) : null;
            if (keyName is not null) { node.Props["key"] = keyName; if (!disabled) _result.Keys.Add(keyName); }
            ret = new Dictionary<string, object?>
            {
                ["clicked"] = !disabled && (_event is { Kind: "click" } c && c.Target == node.Key
                    || keyName is not null && _event is { Kind: "key" } e && e.Target == keyName),
            };
        }
        else if (type == "box" && node.Props.GetValueOrDefault("id") is { } boxId)
        {
            // A box with an id answers the pointer (docs/reference.md, Events).
            string id = Str(boxId);
            node.Key = id;
            if (!_boxIds.Add(id)) _result.Warnings.Add($"box: two boxes have the id '{id}': the second does not answer the pointer");
            double bx = 0, by = 0;
            bool mine = _event is { Kind: "click" or "rclick" or "press" or "drag" or "release" } e && e.Reaches(id, out bx, out by);
            ret = new Dictionary<string, object?>
            {
                ["hovered"] = _host.Hovered.Contains(id),
                ["clicked"] = mine && _event!.Kind == "click",
                ["rightClicked"] = mine && _event!.Kind == "rclick",
                ["pressed"] = mine && _event!.Kind is "press" or "drag",
                ["released"] = mine && _event!.Kind == "release",
                ["x"] = mine ? bx : null, ["y"] = mine ? by : null,
                ["dx"] = mine ? _event!.Dx : null, ["dy"] = mine ? _event!.Dy : null,
            };
        }

        if (sorted) ret = SortAndPage(node);

        // Charts (docs/charts.md): their marks go in a plot, a series' points are numbers.
        if (type is "series" or "dots" or "rule" or "point" && _plots == 0)
            throw new DocError($"{type}() goes inside plot {{ }}");
        if (type is "series" or "dots") Points(node);
        if (type == "rule" && node.Props.GetValueOrDefault("x") is null && node.Props.GetValueOrDefault("y") is null)
            throw new DocError("rule() takes x: or y:");
        CheckChart(node, _stack[^1]);
        CheckMotion(node);

        // Tabs are an input whose value is the title of the tab that shows (the first, until one is
        // picked); only that tab's block runs.
        Tabbed? tabbed = null;
        bool runs = true;
        if (type == "tabs")
        {
            node.Key = Norm(node.Props.GetValueOrDefault("id") ?? node.Props.GetValueOrDefault("label"));
            tabbed = new Tabbed { Active = _state.TryGetValue(node.Key, out var st) ? Str(st) : node.Props.GetValueOrDefault("value") is { } v ? Str(v) : null };
        }
        else if (type == "tab")
        {
            if (_tabs.Count == 0) throw new DocError("tab() goes inside tabs { }");
            var within = _tabs[^1];
            string title = Str(node.Props.GetValueOrDefault("title"));
            within.Active ??= title;
            runs = title == within.Active;
            node.Props["active"] = runs;
        }

        _stack[^1].Add(node);
        if (block is not null)
        {
            if (!Containers.Contains(type)) throw new DocError($"{type}() does not take a {{ block }}");
            if (tabbed is not null) _tabs.Add(tabbed);
            if (type == "plot") _plots++;
            _stack.Add(node.Children);
            try { if (runs) block(); }
            finally
            {
                _stack.RemoveAt(_stack.Count - 1);
                if (tabbed is not null) _tabs.RemoveAt(_tabs.Count - 1);
                if (type == "plot") _plots--;
            }
        }
        if (tabbed is not null)
        {
            node.Props["value"] = tabbed.Active;
            ret = tabbed.Active;
        }
        if (type == "list" && ret is Dictionary<string, object?> r)
            r["count"] = (double)node.Children.Count(c => c.Type == "item");
        return ret;
    }

    // A table that sorts or pages is an input: its state is {sort, desc, page} (sort the index of a
    // column, page from 1), and the rows it draws are sorted and cut here, so a frame is the page shown.
    // A cell sorts by its number, else its text: a record cell by its value, text or badge.
    private Dictionary<string, object?> SortAndPage(FrameNode node)
    {
        node.Key = Norm(node.Props.GetValueOrDefault("id") ?? "table");
        var columns = node.Props.GetValueOrDefault("columns") as List<object?> ?? [];
        var rows = node.Props.GetValueOrDefault("rows") as List<object?> ?? throw new DocError("table() takes rows: a list of lists of cells");
        var st = _state.GetValueOrDefault(node.Key) as Dictionary<string, object?>;
        // The sort is kept by the column's head, so it stays on that column when the document shows other
        // columns (at another page.width): its index is found again each frame, and a head not shown sorts
        // nothing. An index (set("orders", {sort: 2})) still names the column at that place.
        int? by = st?.GetValueOrDefault("sort") switch
        {
            double c when c >= 0 && c < Math.Max(columns.Count, 1) => (int)c,
            string head when columns.FindIndex(h => Head(h) == head) is var at and >= 0 => at,
            _ => null,
        };
        bool desc = Truthy(st?.GetValueOrDefault("desc"));
        _budget.Steps(rows.Count);
        static object? Cell(object? row, int i)
        {
            var v = row is List<object?> cells ? cells.ElementAtOrDefault(i) : i == 0 ? row : null;
            return v is Dictionary<string, object?> r ? r.GetValueOrDefault("value") ?? r.GetValueOrDefault("text") ?? r.GetValueOrDefault("badge") : v;
        }
        static int Order(object? a, object? b) => (a, b) switch
        {
            (null, null) => 0, (null, _) => 1, (_, null) => -1,
            (double x, double y) => x.CompareTo(y),
            (double, _) => -1, (_, double) => 1,
            _ => string.Compare(Str(a), Str(b), StringComparison.OrdinalIgnoreCase),
        };
        // Empty cells last, whichever way it sorts.
        var shown = by is int col
            ? rows.OrderBy(r => Cell(r, col), Comparer<object?>.Create((a, b) => a is null || b is null ? Order(a, b) : desc ? Order(b, a) : Order(a, b))).ToList()
            : rows;
        int size = node.Props.GetValueOrDefault("page") is double p && p >= 1 ? (int)p : 0;
        int pages = size == 0 ? 1 : Math.Max(1, (shown.Count + size - 1) / size);
        int page = st?.GetValueOrDefault("page") is double pg ? Math.Clamp((int)pg, 1, pages) : 1;
        if (size > 0) shown = shown.Skip((page - 1) * size).Take(size).ToList();
        node.Props["rows"] = shown;
        var value = new Dictionary<string, object?>
        {
            ["sort"] = by is int b ? (double)b : null, ["column"] = by is int bc ? Head(columns.ElementAtOrDefault(bc)) : null,
            ["desc"] = desc, ["page"] = (double)page,
        };
        node.Props["value"] = value;
        node.Props["pages"] = (double)pages;
        node.Props["total"] = (double)rows.Count;
        return new Dictionary<string, object?>(value) { ["pages"] = (double)pages };
    }

    // A column's head as the table's sort names it: its text.
    private static string Head(object? column) => Str(column is Dictionary<string, object?> r ? r.GetValueOrDefault("text") ?? r.GetValueOrDefault("label") : column);

    // `card("x") { … }` : the call's arguments, then its block inside it. A fn of the
    // document's given a block draws it where it says slot().
    private object? WithBlock(Expr e, IReadOnlyList<Stmt> block, Scope s)
    {
        if (e is NameRef nr) e = new CallExpr(nr, [], []);
        if (e is CallExpr { Callee: NameRef { Name: var fnName } } fnCall && s.Has(fnName) && s.Lookup(fnName) is DocFn fn)
        {
            var fnArgs = fnCall.Args.Select(a => _ev.Eval(a, s)).ToList();
            var fnNamed = new Dictionary<string, object?>();
            foreach (var (k, v) in fnCall.Named) fnNamed[k] = _ev.Eval(v, s);
            _given = (block, s);
            try { return fn.Invoke(fnArgs, fnNamed); }
            finally { _given = null; }
        }
        if (e is not CallExpr { Callee: NameRef { Name: var name } } call || !Containers.Contains(name))
            throw new DocError("only a container or a fn of the document's takes a { block }");
        var args = call.Args.Select(a => _ev.Eval(a, s)).ToList();
        var named = new Dictionary<string, object?>();
        foreach (var (k, v) in call.Named) named[k] = _ev.Eval(v, s);
        // In a layer, w and h are the box's size, known when it is drawn: a w or h of the document's is hidden there.
        if (name == "layer")
            foreach (var hidden in new[] { "w", "h" }.Where(s.Has))
                _result.Warnings.Add($"layer: inside it {hidden} is the box's {(hidden == "w" ? "width" : "height")}, so the {hidden} outside it is hidden; give that one another name");
        var inner = name == "layer" ? s.Child(new() { ["w"] = new Dim("w"), ["h"] = new Dim("h") }) : s.Child();
        return Draw(name, args, named, () => Block(block, inner));
    }

    /// <summary>A fn of the document's: positional and named arguments, defaults, and a slot.</summary>
    private sealed class DocFn(Interpreter it, FnStmt fn, Scope scope) : Callable
    {
        public override bool TakesNamed => true;

        public override object? Invoke(IReadOnlyList<object?> args, IReadOnlyDictionary<string, object?>? named)
        {
            if (!it._calling.Add(fn.Name)) throw new DocError($"{fn.Name}() calls itself; documents may not recurse");
            var vars = new Dictionary<string, object?>();
            for (int i = 0; i < fn.Params.Count; i++)
            {
                var (p, fallback) = fn.Params[i];
                vars[p] = i < args.Count ? args[i]
                    : named is not null && named.TryGetValue(p, out var v) ? v
                    : fallback is not null ? it._ev.Eval(fallback, scope) : null;
            }
            if (named is not null)
                foreach (var key in named.Keys)
                    if (!fn.Params.Any(p => p.Name == key)) { it._calling.Remove(fn.Name); throw new DocError($"{fn.Name}() has no parameter '{key}'"); }
            it._slots.Add(it._given);
            it._given = null;
            try
            {
                it.Block(fn.Body, scope.Child(vars));
                return null;
            }
            catch (ReturnSignal r) { return r.Value; }
            finally
            {
                it._slots.RemoveAt(it._slots.Count - 1);
                it._calling.Remove(fn.Name);
            }
        }
    }

    private sealed class ReturnSignal(object? value) : Exception
    {
        public object? Value { get; } = value;
    }

    private void Block(IReadOnlyList<Stmt> stmts, Scope s)
    {
        foreach (var st in stmts)
        {
            _budget.Spend();
            try
            {
                switch (st)
                {
                    case LetStmt l:
                        s.Vars[l.Name] = l.Block is { } lb ? WithBlock(l.Value, lb, s) : _ev.Eval(l.Value, s);
                        break;
                    case DoStmt d:
                        if (d.Block is { } db) WithBlock(d.Value, db, s);
                        else _ev.Eval(d.Value, s);
                        break;
                    case IfStmt i:
                        if (Truthy(_ev.Eval(i.Test, s))) Block(i.Then, s.Child());
                        else if (i.Else is { } other) Block(other, s.Child());
                        break;
                    case ForStmt f:
                    {
                        if (_ev.Eval(f.List, s) is not List<object?> xs)
                            throw new DocError($"for: '{Str(_ev.Eval(f.List, s))}' is not a list");
                        for (int k = 0; k < xs.Count; k++)
                        {
                            var cs = s.Child(new() { [f.Name] = xs[k], ["index"] = (double)k });
                            if (f.Where is { } w && !Truthy(_ev.Eval(w, cs))) continue;
                            Block(f.Body, cs);
                        }
                        break;
                    }
                    case ReturnStmt r:
                        throw new ReturnSignal(r.Value is null ? null : _ev.Eval(r.Value, s));
                    case SetStmt set:
                    {
                        var scope = s;
                        while (scope is not null && !scope.Vars.ContainsKey(set.Name)) scope = scope.Parent;
                        if (scope is null) throw new DocError($"{set.Name} = … needs a `let {set.Name}` first");
                        scope.Vars[set.Name] = _ev.Eval(set.Value, s);
                        break;
                    }
                    case FnStmt fn:
                        s.Vars[fn.Name] = new DocFn(this, fn, s);
                        break;
                }
            }
            catch (DocError e) when (!e.Message.Contains(" at line ", StringComparison.Ordinal))
            {
                string message = $"{e.Message} at {Lexer.LineCol(_source, st.Pos)}";
                throw e is EffectOutsideEvent ? new EffectOutsideEvent(message) : new DocError(message);
            }
        }
    }
}
