// The bib document language, headless. Every case in cases/ is a reference
// document from the language benchmark, driven by its task's checks through
// the Python reference interpreter: each frame, input change and click, with
// the effects it caused. Replaying the steps here must give the same frames
// and effects. The builtin-*.json cases are written by hand, their values worked out
// apart from this code (Python's datetime and colorsys, a splitmix64 of its own); a step
// with "error" expects the block to fail saying that. The checks after the cases cover
// what the cases do not reach.
using System.Text;
using System.Text.Json.Nodes;
using BibDoc;

int failed = 0, passed = 0;
void Check(string name, bool ok, string detail = "")
{
    if (ok) { passed++; return; }
    failed++;
    Console.WriteLine($"FAIL {name}{(detail.Length > 0 ? ": " + detail : "")}");
}

string casesDir = Path.Combine(AppContext.BaseDirectory, "cases");
if (!Directory.Exists(casesDir)) casesDir = Path.Combine(Directory.GetCurrentDirectory(), "cases");
int caseCount = 0;
foreach (var file in Directory.GetFiles(casesDir, "*.json").Order(StringComparer.Ordinal))
{
    caseCount++;
    var c = JsonNode.Parse(File.ReadAllText(file))!;
    string name = c["name"]!.GetValue<string>();
    var session = new DocSession([c["source"]!.GetValue<string>()], FromJson(c["data"]));
    int n = 0;
    foreach (var step in c["steps"]!.AsArray())
    {
        n++;
        string op = step!["op"]!.GetValue<string>();
        string at = $"{name} step {n} ({op})";
        switch (op)
        {
            case "session":
                session = new DocSession([c["source"]!.GetValue<string>()], FromJson(step["data"]));
                break;
            case "frame":
            {
                var frame = session.Frame();
                // A step may expect the block to fail: "error" is part of what it must say.
                if (step["error"]?.GetValue<string>() is { } expected)
                {
                    string got = frame.Errors[0]?.Message ?? "no error";
                    Check(at, got.Contains(expected, StringComparison.Ordinal), $"expected an error saying '{expected}', got: {got}");
                    break;
                }
                if (frame.Errors[0] is { } e) { Check(at, false, e.Message); break; }
                var sb = new StringBuilder("{\"type\":\"root\",\"children\":[");
                for (int i = 0; i < frame.Blocks[0].Count; i++) { if (i > 0) sb.Append(','); frame.Blocks[0][i].WriteJson(sb); }
                sb.Append("]}");
                var actual = JsonNode.Parse(sb.ToString());
                Check(at, Same(step["frame"], actual, out var why), why);
                break;
            }
            case "set":
                session.Set(step["key"]!.GetValue<string>(), FromJson(step["value"]));
                break;
            case "click":
            {
                var result = session.Click(step["key"]!.GetValue<string>());
                if (result.Errors[0] is { } e) { Check(at, false, e.Message); break; }
                var sb = new StringBuilder("[");
                for (int i = 0; i < result.Effects.Count; i++) { if (i > 0) sb.Append(','); result.Effects[i].WriteJson(sb); }
                sb.Append(']');
                Check(at, Same(step["effects"], JsonNode.Parse(sb.ToString()), out var why), why);
                break;
            }
        }
    }
}
Check("cases found", caseCount > 0, casesDir);

// ── rules the cases do not reach ─────────────────────────────────────────────

string? ErrorOf(string src, object? data = null) => new DocSession([src], data).Frame().Errors[0]?.Message;
FrameNode? First(string src, object? data = null) => new DocSession([src], data).Frame().Blocks[0].FirstOrDefault();

Check("an effect while drawing is an error",
    ErrorOf("send(\"hi\")")?.Contains("ran while drawing") == true, ErrorOf("send(\"hi\")") ?? "no error");
Check("push names the alternative",
    ErrorOf("let xs = []\nxs.push(1)")?.Contains("[...xs, x]") == true, ErrorOf("let xs = []\nxs.push(1)") ?? "no error");
Check("recursion is refused",
    ErrorOf("fn f(n) { return f(n) }\ntext(f(1))")?.Contains("may not recurse") == true, ErrorOf("fn f(n) { return f(n) }\ntext(f(1))") ?? "no error");
Check("a lambda that calls itself is refused, not a crash",
    ErrorOf("let f = x => f(x + 1)\nstat(\"n\", f(1))")?.Contains("f() calls itself") == true, ErrorOf("let f = x => f(x + 1)\nstat(\"n\", f(1))") ?? "no error");
Check("a lambda called again after it returned is fine",
    First("let inc = x => x + 1\nstat(\"n\", inc(inc(inc(1))) + [1, 2].map(inc).length)")?.Props["value"] is 6d);
Check("a program that does not stop runs out of steps",
    ErrorOf("let xs = [1,2,3,4,5,6,7,8,9,10]\nfor a in xs { for b in xs { for c in xs { for d in xs { for e in xs { for f in xs { let x = a } } } } } }")?.Contains("budget") == true);
// A document small in steps can still build something huge: each of these would take
// gigabytes, or hours, without the size budget.
const string Doubled = "let d = [1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 11, 12, 13, 14, 15, 16, 17, 18, 19, 20, 21, 22, 23, 24, 25, 26, 27, 28, 29, 30]\n";
foreach (var (what, src) in new[]
{
    ("a string doubled", Doubled + "let s = d.reduce((acc, k) => acc + acc, \"xxxxxxxx\")\ntext(\"{s.length}\")"),
    ("a template doubled", Doubled + "let s = d.reduce((acc, k) => \"{acc}{acc}\", \"xxxxxxxx\")\ntext(\"{s.length}\")"),
    ("a list spread into itself", Doubled + "let s = d.reduce((acc, k) => [...acc, ...acc], [1, 2, 3, 4])\ntext(\"{s.length}\")"),
    ("a list concatenated to itself", Doubled + "let s = d.reduce((acc, k) => acc.concat(acc), [1, 2, 3, 4])\ntext(\"{s.length}\")"),
    ("a big list flatMapped", Doubled + "let big = d.reduce((acc, k) => acc.length > 100000 ? acc : [...acc, ...acc], [1])\nlet s = d.flatMap(_ => big).flatMap(_ => big)\ntext(\"{s.length}\")"),
    ("a big list searched in a loop", Doubled + "let big = d.reduce((acc, k) => acc.length > 100000 ? acc : [...acc, ...acc], [1])\nfor i in d { for j in d { let x = big.includes(2) } }"),
})
    Check($"{what} runs out of room, and does not take the machine with it",
        ErrorOf(src)?.Contains("size budget") == true, ErrorOf(src) ?? "no error");
// Shared lists: [n, n] again and again is 2^30 items as text, but only 60 in memory.
const string Nested = Doubled + "let n = d.reduce((acc, k) => [acc, acc], [1])\n";
Check("a block that runs out of room fails alone: the next one still draws",
    new DocSession([Doubled + "let s = d.reduce((acc, k) => acc + acc, \"xxxxxxxx\")", "stat(\"Still here\", 42)"], null).Frame()
        is { } both && both.Errors[0]?.Message.Contains("size budget") == true && both.Errors[1] is null
        && both.Blocks[1].FirstOrDefault()?.Props["value"] is 42d);
Check("a block that runs out of steps fails alone too",
    new DocSession(["let xs = [1,2,3,4,5,6,7,8,9,10]\nfor a in xs { for b in xs { for c in xs { for d in xs { for e in xs { for f in xs { let x = a } } } } } }", "stat(\"Still here\", 42)"], null).Frame()
        is { } steps && steps.Errors[0]?.Message.Contains("step budget") == true && steps.Errors[1] is null);
Check("a list that holds itself many times over is written out cut short",
    First(Nested + "text(\"{n}\")")?.Text("text") is { } cut && cut.EndsWith('…') && cut.Length <= Values.ReadLimit + 1);
Check("comparing two such lists runs out of room",
    ErrorOf(Nested + "let m = d.reduce((acc, k) => [acc, acc], [1])\ntext(\"{n == m}\")")?.Contains("size budget") == true);
Check("toFixed takes at most 100 digits", First("text((1).toFixed(1000000000))")?.Text("text")?.Length == 102);
Check("unique keeps the first of each, lists and records too",
    First("text(\"{unique([1, \"1\", 1, [1], [1], {a: 1}, {a: 1}, null, null, true])}\")")?.Text("text") is "1,1,1,{'a': 1},null,true");
Check("errors name the line", ErrorOf("text(\"a\")\ntext(nope)")?.Contains("line 2") == true, ErrorOf("text(\"a\")\ntext(nope)") ?? "");
Check("Math has the functions of JavaScript's",
    First("stat(\"x\", round(Math.sin(Math.PI / 2) + Math.sqrt(16) + Math.pow(2, 3) + Math.log(Math.exp(1)) + Math.atan2(0, 1), 6))")?.Props["value"] is 14d);
Check("two inputs of one key are a warning",
    new DocSession(["slider(\"w(AA)\", 0, 2)\nslider(\"w(aa)\", 0, 2)\nslider(\"w(BB)\", 0, 2)"], null).Frame().Warnings
        is [var dup] && dup.Contains("'w(aa)' is the same input as 'w(AA)'"));
Check("numbers may have an exponent", First("stat(\"x\", 3.156e7 + 2E-1 + 1e+2)")?.Props["value"] is 31560100.2d);
Check("split on nothing gives the letters", First("chips(\"ABC\".split(\"\"))")?.Props["items"] is List<object?> { Count: 3 });
Check("flatMap gives the index too", First("chips([5, 6].flatMap((n, j) => [j, n]))")?.Props["items"] is List<object?> { Count: 4 } fm && fm[2] is 1d);
Check("w in min is an error, not a shape that is not drawn",
    ErrorOf("box(width: 100, height: 50) { layer { circle(w / 2, 20, min([w, 10])) } }")?.Contains("w and h are only known") == true);
string? TextOf(string src) => First(src)?.Props["text"] as string;
Check("fmt groups thousands and keeps two decimals at most", TextOf("text(fmt(1234567.5))") == "1,234,567.5" && TextOf("text(fmt(0.125))") == "0.13" && TextOf("text(fmt(-3))") == "-3", TextOf("text(fmt(1234567.5))") ?? "");
Check("fmt with digits keeps them", TextOf("text(fmt(2, 2))") == "2.00" && TextOf("text(fmt(1999.996, 2))") == "2,000.00");
Check("fmt compact and sign", TextOf("text(fmt(1000, compact: true))") == "1k" && TextOf("text(fmt(3456789, compact: true))") == "3.5M"
    && TextOf("text(fmt(5, sign: true))") == "+5" && TextOf("text(fmt(0, sign: true))") == "0", TextOf("text(fmt(3456789, compact: true))") ?? "");
Check("a choice takes style: segmented", First("choice(\"Shape\", [\"a\", \"b\"], style: segmented)")?.Props["style"] as string == "segmented");
{
    const string tabsSrc = "let v = tabs(\"View\") {\n  tab(\"Chart\") { text(\"chart\") }\n  tab(\"Table\") { text(\"table\") }\n}\ntext(\"showing {v}\")";
    var tabsDoc = new DocSession([tabsSrc], null);
    var f1 = tabsDoc.Frame();
    var t1 = f1.Blocks[0][0];
    Check("tabs show the first tab, and run only its block",
        f1.Errors[0] is null && t1.Props["value"] as string == "Chart" && t1.Children[0].Children.Count == 1 && t1.Children[1].Children.Count == 0
        && f1.Blocks[0][1].Props["text"] as string == "showing Chart", f1.Errors[0]?.Message ?? "");
    tabsDoc.Set(t1.Key!, "Table");
    var f2 = tabsDoc.Frame();
    Check("a picked tab shows instead", f2.Blocks[0][0].Children[1].Children.Count == 1 && f2.Blocks[0][0].Children[0].Children.Count == 0
        && f2.Blocks[0][1].Props["text"] as string == "showing Table");
    Check("a tab outside tabs is an error", ErrorOf("tab(\"x\") { text(\"y\") }")?.Contains("inside tabs") == true);
}
{
    var plotted = new DocSession(["plot(y: [0, 1], log: \"x\") {\n  series(\"S\", [1, 10, 100], [\"0.5\", 0.25, 0.125], tone: accent, fill: true)\n  rule(y: 0.5, label: \"half\")\n  point(10, 0.25, label: \"here\")\n}"], null).Frame();
    var plot = plotted.Blocks[0].FirstOrDefault();
    Check("a plot holds its series, rules and points, with numbers for points",
        plotted.Errors[0] is null && plot?.Type == "plot" && plot.Children.Select(c => c.Type).SequenceEqual(["series", "rule", "point"])
        && plot.Children[0].Props["ys"] is List<object?> { Count: 3 } ys && ys[0] is 0.5d, plotted.Errors[0]?.Message ?? "");
}
Check("a series outside a plot is an error", ErrorOf("series(\"a\", [1], [2])")?.Contains("inside plot") == true);
Check("a rule needs x or y", ErrorOf("plot { rule(label: \"x\") }")?.Contains("x: or y:") == true);
Check("uneven xs and ys draw the shorter, with a warning",
    new DocSession(["plot { series(\"a\", [1, 2, 3], [1, 2]) }"], null).Frame() is var uneven
    && uneven.Blocks[0][0].Children[0].Props["xs"] is List<object?> { Count: 2 } && uneven.Warnings.Any(w => w.Contains("2 points drawn")));
Check("bars take {label, value} records", First("bars([{label: \"a\", value: 3}])")?.Type == "bars" && ErrorOf("bars([1, 2])")?.Contains("{label, value}") == true);
// More charts: pie, stacks, heatmap, stat's delta and spark, arc and path in a layer, tones as hex.
{
    var pie = First("pie([{label: \"a\", value: 3}, {label: \"b\", value: 1, tone: \"#D9A441\"}], hole: 0.6, label: \"75%\")");
    Check("a pie takes {label, value} records and a hole", pie?.Type == "pie" && pie.Props["hole"] is 0.6d);
    Check("a pie's slice is not below 0", ErrorOf("pie([{label: \"a\", value: -1}])")?.Contains("less than 0") == true);
    Check("a pie's hole is below 1", ErrorOf("pie([{label: \"a\", value: 1}], hole: 1.5)")?.Contains("from 0 up to 1") == true);
    Check("a pie's label without a hole is warned about",
        new DocSession(["pie([{label: \"a\", value: 1}], label: \"x\")"], null).Frame().Warnings.Any(w => w.Contains("hole")));
    Check("a hex tone is a tone", new DocSession(["bars([{label: \"a\", value: 1, tone: \"#d64569\"}])"], null).Frame().Warnings.Count == 0);
    Check("a tone that is neither is warned about",
        new DocSession(["plot { series(\"a\", [1, 2], [1, 2], tone: \"red\") }"], null).Frame().Warnings.Any(w => w.Contains("'red' is not a tone")));

    var stacked = new DocSession(["plot {\n  series(\"a\", [1, 2], [1, 2], stack: \"s\")\n  series(\"b\", [1, 2], [3, 4], stack: \"s\")\n}"], null).Frame();
    Check("series in a stack keep its name", stacked.Errors[0] is null && stacked.Blocks[0][0].Children.All(c => c.Props["stack"] as string == "s"), stacked.Errors[0]?.Message ?? "");
    Check("series in a stack share their xs",
        ErrorOf("plot {\n  series(\"a\", [1, 2], [1, 2], stack: \"s\")\n  series(\"b\", [1, 3], [3, 4], stack: \"s\")\n}")?.Contains("same xs") == true);
    Check("stacked bars take parts", First("bars([{label: \"Mon\", parts: [{label: \"Read\", value: 2}]}], stack: true)")?.Type == "bars"
        && ErrorOf("bars([{label: \"Mon\", value: 2}], stack: true)")?.Contains("parts") == true);

    var heat = First("heatmap([1, null, 3, 4, 5, 6, 7, 8, 9, 10])");
    Check("a heatmap has seven rows and as many columns as its values need", heat?.Props["rows"] is 7d && heat.Props["columns"] is 2d
        && heat.Props["values"] is List<object?> { Count: 10 } hv && hv[1] is null);
    Check("a heatmap's value is a number or null", ErrorOf("heatmap([1, \"x\"])")?.Contains("number or null") == true);
    Check("a heatmap's labels are {x, y}", ErrorOf("heatmap([1], labels: [\"a\"])")?.Contains("{x: [...], y: [...]}") == true);
    Check("a heatmap draws what its grid holds, with a warning",
        new DocSession(["heatmap([1, 2, 3, 4, 5], columns: 2, rows: 2)"], null).Frame() is var hf
        && hf.Blocks[0][0].Props["values"] is List<object?> { Count: 4 } && hf.Warnings.Any(w => w.Contains("4 drawn")));

    var stat = First("stat(\"Revenue\", 48200, delta: 12.4, spark: [1, \"2\", 3])");
    Check("a stat takes a delta and a spark of numbers", stat?.Props["delta"] is 12.4d && stat.Props["spark"] is List<object?> { Count: 3 } sp && sp[1] is 2d);
    Check("a stat's delta is a number", ErrorOf("stat(\"x\", 1, delta: \"up\")")?.Contains("delta is a number") == true);

    var shapes = new DocSession(["box(width: 100, height: 100) {\n  layer {\n    arc(w / 2, h / 2, 40, 0, 0.75, width: 8, cap: \"round\")\n    path([[0, 0], [w / 2, h - 10], [w, 0]], arrow: \"end\", dash: [4, 2])\n    line(0, 0, w, h, dash: [3, 3])\n  }\n}"], null).Frame();
    var layer = shapes.Blocks[0].FirstOrDefault()?.Children.FirstOrDefault();
    Check("arc, path and a dashed line go in a layer, with w and h in a path's points",
        shapes.Errors[0] is null && layer?.Children.Select(c => c.Type).SequenceEqual(["arc", "path", "line"]) == true
        && layer.Children[1].Props["points"] is List<object?> { Count: 3 } pts && pts[1] is List<object?> { Count: 2 } mid && mid[0] is Dim { Axis: "w", K: 0.5 } && mid[1] is Dim { Axis: "h", C: -10 },
        shapes.Errors[0]?.Message ?? "");
    Check("an arc's turns are numbers", ErrorOf("arc(10, 10, 5, 0, \"half\")")?.Contains("number of turns") == true);
    Check("an arc's cap is butt, round or square", ErrorOf("arc(10, 10, 5, 0, 0.5, cap: \"flat\")")?.Contains("\"round\"") == true);
    Check("a path's point is [x, y]", ErrorOf("path([[0, 0], [1]])")?.Contains("each point is [x, y]") == true
        && ErrorOf("path([[0, 0]])")?.Contains("two or more") == true);
    Check("a path's arrow is end, start or both", ErrorOf("path([[0, 0], [1, 1]], arrow: \"tip\")")?.Contains("\"both\"") == true);
    Check("a dash is [on, off]", ErrorOf("line(0, 0, 1, 1, dash: [4])")?.Contains("[on, off]") == true);
}
Check("a frame counts its steps", new DocSession(["let xs = [1, 2, 3].map(x => x * 2)\ntext(str(xs.length))"], null).Frame().Steps is > 0 and < 1000);
Check("tone names are constants", First("badge(\"x\", tone: danger)")?.Props["tone"] as string == "danger");
Check("a line continues before ?",
    First("let n = 2\nlet t = n > 1\n  ? \"many\"\n  : \"few\"\ntext(t)")?.Props["text"] as string == "many");
Check("a line continues before < and >",
    First("let n = 2\nlet t = n\n  > 1\ntext(\"{t}\")")?.Props["text"] as string == "true");
Check("a line that starts with - is its own statement, with a warning",
    new DocSession(["let c = 1\n  - 1\ntext(\"{c}\")"], null).Frame() is var minus
    && minus.Blocks[0][0].Props["text"] as string == "1" && minus.Warnings.Any(w => w.Contains("line 2:3") && w.Contains("starts with -")),
    string.Join("; ", minus.Warnings));
Check("a - inside a block or fn is found too, without running it",
    new DocSession(["fn f() {\n  if false { -1 }\n}"], null).Frame().Warnings.Any(w => w.Contains("line 2:")));
Check("lambda parameters need commas", ErrorOf("let g = (p q) => p + q")?.Contains("expected ','") == true, ErrorOf("let g = (p q) => p + q") ?? "");
Check("lambda parameters are names", ErrorOf("let g = (p,, q) => p")?.Contains("parameter's name") == true, ErrorOf("let g = (p,, q) => p") ?? "");
Check("fn parameters need commas", ErrorOf("fn f(x y = 2) { return x }")?.Contains("expected ','") == true, ErrorOf("fn f(x y = 2) { return x }") ?? "");
Check("a key in quotes needs a value", ErrorOf("let o = {\"a\"}")?.Contains("needs a value") == true, ErrorOf("let o = {\"a\"}") ?? "");
Check("a bare name is still a key and its value", First("let a = 3\nlet o = {a, \"b c\": 4}\ntext(\"{o.a}{o[\"b c\"]}\")")?.Props["text"] as string == "34");
Check("a lambda may have a body",
    First("let f = x => { let y = x * 2; return y + 1 }\ntext(\"{f(3)}\")")?.Props["text"] as string == "7");
Check("a local may be reassigned",
    First("let xs = []\nfor i in [1, 2, 3] { xs = [...xs, i * 10] }\ntext(xs.join(\"-\"))")?.Props["text"] as string == "10-20-30");
Check("quotes inside {} stay in the string",
    First("let s = \"all\"\ntext(\"Export {s == \"all\" ? 1 : 2}\")")?.Props["text"] as string == "Export 1");
Check("a list returns its count",
    First("let l = list(\"L\") { for x in [1,2,3] where x > 1 { item(x, \"x\") } }\ntext(\"{l.count}\")") is null
    || new DocSession(["let l = list(\"L\") { for x in [1,2,3] where x > 1 { item(x, \"x\") } }\ntext(\"{l.count}\")"], null)
        .Frame().Blocks[0][1].Props["text"] as string == "2");

// Builtins pay for their work: a long range or a long walk of working days runs out, it does not hang.
Check("a huge range runs out of room", ErrorOf("let xs = range(1e12)")?.Contains("size budget") == true, ErrorOf("let xs = range(1e12)") ?? "no error");
Check("a range costs a step an item",
    new DocSession(["let xs = range(5000)"], null).Frame().Steps - new DocSession(["let xs = range(5)"], null).Frame().Steps is > 4900 and < 5100);
Check("a long walk of working days runs out of steps",
    ErrorOf("text(workdays(\"2026-01-01\", 900000000))")?.Contains("step budget") == true);
Check("a seed is a number or text", ErrorOf("text(\"{random(null)}\")")?.Contains("the seed must be") == true);
Check("a bad skip date is named", ErrorOf("text(workdays(\"2026-01-01\", 2, skip: [\"2026-13-01\"]))")?.Contains("no month 13") == true);

// One program across blocks: a let in the first block is seen by the second.
var two = new DocSession(["let total = 40 + 2", "stat(\"Total\", total)"], null).Frame();
Check("blocks share one scope", two.Blocks[1].FirstOrDefault()?.Props["value"] is 42d, two.Errors[1]?.Message ?? "");
var broken = new DocSession(["text(", "text(\"still drawn\")"], null).Frame();
Check("a block that does not parse leaves the others drawing",
    broken.Errors[0] is not null && broken.Blocks[1].FirstOrDefault()?.Props["text"] as string == "still drawn");

// Front matter.
var meta = """
    ---
    title: Which supplier
    data:
      vendors:
        - { name: Northwind, price: 41000 }
        - name: "Contoso Ltd"
          price: 38500
          tags: [quality, "lead: long"]
      today: 2026-11-12
      open: true   # a comment
    ---
    """;
var data = DocSession.DataFrom(meta, out var yamlError) as Dictionary<string, object?>;
Check("front matter parses", data is not null, yamlError ?? "");
var vendors = data?["vendors"] as List<object?>;
Check("flow and block records", vendors is [Dictionary<string, object?> { } a, Dictionary<string, object?> b]
    && a["name"] as string == "Northwind" && a["price"] is 41000d && b["name"] as string == "Contoso Ltd" && b["price"] is 38500d);
Check("a flow list with a quoted colon",
    vendors?[1] is Dictionary<string, object?> v2 && v2["tags"] is List<object?> { Count: 2 } tags && tags[1] as string == "lead: long");
Check("scalars", data?["today"] as string == "2026-11-12" && data?["open"] is true);

// Data beside the section that uses it: `bib data` blocks add their keys to data.
var merged = DocSession.DataFrom("---\ndata:\n  asof: 12 Nov\n---", ["review:\n  asked: [a, b]", "models:\n  - title: x"], out var mergeError)
    as Dictionary<string, object?>;
Check("data blocks add their keys", mergeError is null && merged?["asof"] as string == "12 Nov"
    && merged?["review"] is Dictionary<string, object?> review && review["asked"] is List<object?> { Count: 2 }
    && merged?["models"] is List<object?> { Count: 1 }, mergeError ?? "");
var onlyBlocks = DocSession.DataFrom(null, ["steps: [1, 2]"], out var onlyError) as Dictionary<string, object?>;
Check("data blocks need no front matter", onlyError is null && onlyBlocks?["steps"] is List<object?> { Count: 2 });
DocSession.DataFrom("---\ndata:\n  review: 1\n---", ["review: 2"], out var twice);
Check("a key given twice is named", twice?.Contains("'review' is already in the data") == true, twice ?? "no error");
DocSession.DataFrom(null, ["- just a list"], out var notMapping);
Check("a data block must be a mapping", notMapping?.Contains("not a mapping") == true, notMapping ?? "no error");
var shared = new DocSession(["stat(\"Asked\", data.review.asked.length)"], merged).Frame();
Check("blocks read merged data", shared.Blocks[0].FirstOrDefault()?.Props["value"] is 2d, shared.Errors[0]?.Message ?? "");

// State: a click changes the document's own state, and the next frame draws it.
const string Wizard = "let step = state(\"wizard\", 1)\nif button(\"Next\").clicked { set(\"wizard\", step + 1) }\ntext(\"Step {step}\")";
var wizard = new DocSession([Wizard], null);
Check("state starts at its initial value", wizard.Frame().Blocks[0][1].Props["text"] as string == "Step 1");
wizard.Click("next#0");
Check("a click's set() is kept", wizard.Frame().Blocks[0][1].Props["text"] as string == "Step 2");
Check("set() while drawing is an error",
    ErrorOf("set(\"x\", 1)")?.Contains("ran while drawing") == true, ErrorOf("set(\"x\", 1)") ?? "no error");
var hidden = new DocSession(["if state(\"page\", 1) == 1 { input(\"Name\") }\ntext(\"Hello {value(\"Name\")}\")"], null);
hidden.Set("name", "Ada");
Check("value() reads an input by its key", hidden.Frame().Blocks[0][1].Props["text"] as string == "Hello Ada");

// Events (reference, Events): each answers only in the run of its event, and may set() there.
const string Cells = "let n = state(\"n\", 0)\nfor i in [0, 1, 2] {\n  let c = box(id: \"c{i}\", width: 20, height: 20)\n  if c.clicked { set(\"n\", n + 10 * (i + 1)) }\n  if c.rightClicked { set(\"n\", n - 1) }\n  if c.pressed { set(\"at\", [c.x, c.y, c.dx]) }\n}\ntext(\"{n}\")";
var cells = new DocSession([Cells], null);
cells.Fire(new DocEvent("click", "c1"));
Check("a box with an id is clicked", cells.Frame().Blocks[0].Last().Props["text"] as string == "20");
cells.Fire(new DocEvent("rclick", "c1"));
Check("a box is right-clicked", cells.Frame().Blocks[0].Last().Props["text"] as string == "19");
cells.Fire(new DocEvent("drag", "c2", 4, 5, 3, 0));
Check("a box held and moved says where", cells.State.GetValueOrDefault("at") is List<object?> { Count: 3 } where && where[0] is 4d && where[2] is 3d);
cells.Host.Hovered = new HashSet<string> { "c0" };
var hov = new DocSession(["let b = box(id: \"b\")\ntext(\"{b.hovered}\")"], null);
hov.Host.Hovered = new HashSet<string> { "b" };
Check("a box under the pointer is hovered", hov.Frame().Blocks[0].Last().Props["text"] as string == "true");
Check("two boxes of one id are warned of",
    new DocSession(["box(id: \"x\")\nbox(id: \"x\")"], null).Frame().Warnings.Any(w => w.Contains("two boxes have the id 'x'")));

const string Keys = "let n = state(\"n\", 0)\nif key(\"ArrowRight\").pressed { set(\"n\", n + 1) }\nif button(\"Undo\", key: \"Ctrl+Z\").clicked { set(\"n\", n - 5) }\ntext(\"{n}\")";
var keys = new DocSession([Keys], null);
var claimed = keys.Frame().Keys;
Check("the keys a document asks for are named", claimed.SetEquals(["right", "ctrl+z"]), string.Join(", ", claimed));
keys.Fire(new DocEvent("key", "right"));
keys.Fire(new DocEvent("key", "right"));
keys.Fire(new DocEvent("key", "ctrl+z"));
Check("a key presses, and a button's key clicks it", keys.Frame().Blocks[0].Last().Props["text"] as string == "-3");
Check("key names are one however written",
    DocEvent.KeyName("z+Control") == "ctrl+z" && DocEvent.KeyName("Shift+Ctrl+ArrowLeft") == "ctrl+shift+left" && DocEvent.KeyName(" ") == "space" && DocEvent.KeyName("K") == "k");
Check("a disabled button's key is not asked for",
    new DocSession(["button(\"Go\", key: \"g\", disabled: true)"], null).Frame().Keys.Count == 0);
var twin = new DocSession(["for s in [\"a\", \"b\"] { if button(\"→\", id: \"next-{s}\").clicked { set(\"went\", s) } }"], null);
twin.Click("nextb#0");
Check("a button's id tells apart buttons of one label", twin.State.GetValueOrDefault("went") as string == "b");

const string Search = "let q = input(\"Search\")\nif changed(\"Search\") { set(\"page\", 1) }\ntext(\"{state(\"page\", 3)}\")";
var search = new DocSession([Search], null);
Check("changed() is false while drawing", search.Frame().Blocks[0].Last().Props["text"] as string == "3");
search.Set("search", "ab");
search.Fire(new DocEvent("change", "search"));
Check("changed() answers the input's change", search.Frame().Blocks[0].Last().Props["text"] as string == "1");

const string Timer = "let now = clock(every: 0.5)\nlet ends = state(\"ends\", null)\nif button(\"Start\").clicked { set(\"ends\", now + 60) }\nif alarm(ends).rang { set(\"done\", today()) }\ntext(\"{ends == null ? 0 : ends - now}\")";
var timer = new DocSession([Timer], null);
timer.Host.Now = DateTimeOffset.FromUnixTimeSeconds(1_800_000_000);
var tStart = timer.Frame();
Check("clock() asks to be drawn that often", tStart.Every == 0.5 && tStart.Alarms.Count == 0, $"{tStart.Every}");
timer.Click("start#0");
timer.Host.Now = timer.Host.Now.AddSeconds(15);
var tLater = timer.Frame();
Check("clock() reads the host's time", tLater.Blocks[0].Last().Props["text"] as string == "45" && tLater.Alarms is [1_800_000_060d], tLater.Blocks[0].Last().Props["text"] as string ?? "");
timer.Fire(new DocEvent("alarm", DocEvent.AlarmName(1_800_000_060d)));
Check("an alarm rings once its time is fired", timer.State.GetValueOrDefault("done") as string == timer.Host.Now.ToString("yyyy-MM-dd"));

var saved = new DocSession(["if button(\"Save\").clicked { download(\"plan.csv\", \"a,b\\n1,2\"); copy(\"#2f6fd0\") }"], null, contained: true).Click("save#0");
Check("download() and copy() are the reader's own, and a contained document may do them",
    saved.Errors[0] is null && saved.Effects is [{ Kind: "download", Tool: "plan.csv" }, { Kind: "copy", Payload: "#2f6fd0" }], saved.Errors[0]?.Message ?? "");
Check("download() takes a name without folders",
    new DocSession(["if button(\"S\").clicked { download(\"../x\", \"\") }"], null).Click("s#0").Errors[0]?.Message.Contains("without folders") == true);

const string Orders = "let t = table([\"Item\", \"Units\"], data.rows, id: \"orders\", sort: true, page: 2)\ntext(\"{t.column} {t.desc} {t.page}/{t.pages}\")";
var orders = new DocSession([Orders], new Dictionary<string, object?> { ["rows"] = new List<object?> {
    new List<object?> { "pear", 12d }, new List<object?> { "Apple", 3d }, new List<object?> { "fig", 30d }, new List<object?> { "kiwi", null } } });
string Drawn(FrameResult f) => string.Join(",", ((List<object?>)f.Blocks[0][0].Props["rows"]!).Select(r => Values.Str(((List<object?>)r!)[0])));
var o1 = orders.Frame();
Check("a paged table draws its first page, unsorted", Drawn(o1) == "pear,Apple" && o1.Blocks[0][1].Props["text"] as string == "null false 1/2", o1.Blocks[0][1].Props["text"] as string ?? "");
orders.Set("orders", new Dictionary<string, object?> { ["sort"] = 1d, ["desc"] = true, ["page"] = 1d });
var o2 = orders.Frame();
Check("a table sorts by a column's numbers, an empty cell last", Drawn(o2) == "fig,pear" && o2.Blocks[0][1].Props["text"] as string == "Units true 1/2", Drawn(o2));
orders.Set("orders", new Dictionary<string, object?> { ["sort"] = 0d, ["desc"] = false, ["page"] = 9d });
Check("a table sorts text without case, and its page stays in range", Drawn(orders.Frame()) == "kiwi,pear", Drawn(orders.Frame()));

// A sort is kept by the column's head: a document that shows other columns at another width keeps it on that column.
{
    const string Switching = "let cols = page.width >= 700 ? [\"Item\", \"Region\", \"Units\"] : [\"Item\", \"Units\"]\n"
        + "let rows = data.rows.map(r => page.width >= 700 ? [r[0], \"north\", r[1]] : r)\n"
        + "let t = table(cols, rows, id: \"orders\", sort: true)\ntext(\"{t.sort} {t.column} {t.desc}\")";
    var swData = new Dictionary<string, object?> { ["rows"] = new List<object?> {
        new List<object?> { "pear", 12d }, new List<object?> { "Apple", 3d }, new List<object?> { "fig", 30d } } };
    var sw = new DocSession([Switching], swData);
    sw.Set("orders", new Dictionary<string, object?> { ["sort"] = "Units", ["desc"] = true });
    var wideF = sw.Frame();
    Check("set() sorts a table by a column's head", Drawn(wideF) == "fig,pear,Apple" && wideF.Blocks[0][1].Props["text"] as string == "2 Units true",
        $"{Drawn(wideF)} {wideF.Blocks[0][1].Props["text"]}");
    sw.Host.Width = 400;
    var narrowF = sw.Frame();
    Check("a sort by head finds its column again when the columns change", Drawn(narrowF) == "fig,pear,Apple" && narrowF.Blocks[0][1].Props["text"] as string == "1 Units true",
        $"{Drawn(narrowF)} {narrowF.Blocks[0][1].Props["text"]}");
    sw.Set("orders", new Dictionary<string, object?> { ["sort"] = "Region", ["desc"] = false });
    var gone = sw.Frame();
    Check("a sort by a head that is not shown sorts nothing", Drawn(gone) == "pear,Apple,fig" && gone.Blocks[0][1].Props["text"] as string == "null null false",
        $"{Drawn(gone)} {gone.Blocks[0][1].Props["text"]}");
    Check("the table's value names its column", (narrowF.Blocks[0][0].Props["value"] as Dictionary<string, object?>)?.GetValueOrDefault("column") as string == "Units");
}

Check("a layer warns of a w or h it hides",
    new DocSession(["for h in [1] { box(width: 10, height: 10) { layer { rect(0, 0, w, h) } } }"], null).Frame().Warnings.Any(x => x.Contains("the h outside it is hidden")));

var pick = new DocSession(["let c = colour(\"Base\", value: \"#2f6fd0\")\ntext(c)\nlet d = color(\"Other\")\ntext(d)"], null);
Check("colour() is an input of a hex, and color() the same", pick.Frame().Blocks[0][1].Props["text"] as string == "#2f6fd0" && pick.Frame().Blocks[0][3].Props["text"] as string == "#000000");
pick.Set("base", "#c2367a");
Check("set moves a colour", pick.Frame().Blocks[0][1].Props["text"] as string == "#c2367a");

var nest = new DocSession(["let o = box(id: \"outer\") { let i = box(id: \"inner\") { text(\"t\") }\nif i.pressed { set(\"in\", i.x) } }\nif o.pressed { set(\"out\", o.x) }"], null);
nest.Fire(new DocEvent("press", "inner", 3, 4) { Around = [("outer", 10, 20)] });
Check("a press on an inner box reaches the box around it, in its own terms",
    nest.State.GetValueOrDefault("in") is 3d && nest.State.GetValueOrDefault("out") is 13d, $"{nest.State.GetValueOrDefault("in")} {nest.State.GetValueOrDefault("out")}");

Check("a fn named as a widget is warned of", new DocSession(["fn toggle(x) { text(x) }\ntoggle(\"a\")"], null).Frame().Warnings.Any(w => w.Contains("fn toggle hides the widget toggle()")));

// page.width: the width the host draws a block at, given before the run; a host that says nothing gives bibmd's column.
{
    const string Sized = "text(\"{page.width}\")\nbox(width: page.width / 2, minWidth: 120) { text(\"half\") }";
    var wide = new DocSession([Sized], null);
    var f = wide.Frame();
    Check("page.width without a host is the default column", f.Blocks[0][0].Props["text"] as string == "732", f.Blocks[0][0].Props["text"] as string ?? "");
    Check("a box takes minWidth", !f.Warnings.Any(w => w.Contains("minWidth")), string.Join("; ", f.Warnings));
    wide.Host.Width = 400;
    var narrow = wide.Frame();
    Check("page.width is what the host gives", narrow.Blocks[0][0].Props["text"] as string == "400" && narrow.Blocks[0][1].Props["width"] is 200d,
        $"{narrow.Blocks[0][0].Props["text"]} {narrow.Blocks[0][1].Props["width"]}");
    Check("page.width is the same however often a frame is run", wide.Frame().Blocks[0][0].Props["text"] as string == "400");
    Check("a document's own page is its own", new DocSession(["let page = 2\ntext(\"{page}\")"], null).Frame().Blocks[0][0].Props["text"] as string == "2");
}

// page.fontSize and measureText(): the host's body size and how its fonts draw a text, fixed within a run.
{
    const string Measured = "text(\"{page.fontSize}\")\nlet m = measureText(\"Information architecture\", size: sm, weight: bold, width: 100)\ntext(\"{m.width} {m.height} {m.lines}\")";
    var s = new DocSession([Measured], null);
    var f = s.Frame();
    Check("page.fontSize without a host is the default", f.Errors[0] is null && f.Blocks[0][0].Props["text"] as string == "15", f.Errors[0]?.Message ?? f.Blocks[0][0].Props["text"] as string ?? "");
    var est = (f.Blocks[0][1].Props["text"] as string ?? "").Split(' ').Select(double.Parse).ToArray();
    Check("measureText() without a host estimates: two lines at 100 px, no wider", est.Length == 3 && est[0] <= 100 && est[0] > 50 && est[2] == 2 && est[1] > 20,
        f.Blocks[0][1].Props["text"] as string ?? "");
    var asked = new List<TextMeasure.Spec>();
    s.Host.FontSize = 18;
    s.Host.MeasureText = spec => { asked.Add(spec); return new TextMeasure.Result(96, 44, 2); };
    var g = s.Frame();
    Check("page.fontSize is what the host gives", g.Blocks[0][0].Props["text"] as string == "18", g.Blocks[0][0].Props["text"] as string ?? "");
    Check("measureText() asks the host, with the text's size, weight and width", g.Blocks[0][1].Props["text"] as string == "96 44 2"
        && asked is [{ Text: "Information architecture", Size: "sm", Weight: "bold", Face: null, Width: 100d }], g.Blocks[0][1].Props["text"] as string ?? "");
    Check("measureText() without a text fails saying so", ErrorOf("measureText()")?.Contains("measureText() takes a text") == true, ErrorOf("measureText()") ?? "no error");
    Check("measureText(width:) takes px", ErrorOf("measureText(\"a\", width: 0)")?.Contains("width:") == true, ErrorOf("measureText(\"a\", width: 0)") ?? "no error");
    var one = new DocSession(["let m = measureText(\"Kick-off\")\ntext(\"{m.lines}\")"], null).Frame();
    Check("measureText() without a width is one line", one.Blocks[0][0].Props["text"] as string == "1", one.Blocks[0][0].Props["text"] as string ?? "");
}

// A contained host: nothing a document does reaches outside it.
const string Sends = "if button(\"Go\").clicked { send(\"hi\") }";
var contained = new DocSession([Sends], null, contained: true).Click("go#0");
Check("a contained document cannot send",
    contained.Errors[0]?.Message.Contains("reaches outside") == true && contained.Effects.Count == 0, contained.Errors[0]?.Message ?? "no error");
var found = Interpreter.ReachesOutside(["text(\"ok\")", Sends, "let r = {call: 1}\ntext(\"{r.call}\")"]);
Check("reaching outside is found without running", found is ["block 2, line 1:27: send()"], string.Join("; ", found));

// Motion: the renderer eases between frames; a frame holds only where things are, and how they move.
{
    var moving = First("box(id: \"card\", animate: 300, appear: \"pop\", turn: \"front\", shake: 2, pulse: true, key: \"c1\", at: [4, 8]) { text(\"x\") }");
    Check("animate: 300 is {ms, ease} for a renderer, and a box keeps appear, turn, shake, pulse, key and at",
        moving?.Props["animate"] is Dictionary<string, object?> am && am["ms"] is 300d && am["ease"] as string == "out"
        && moving.Props["appear"] as string == "pop" && moving.Props["turn"] as string == "front" && moving.Props["key"] as string == "c1"
        && moving.Props["at"] is List<object?> { Count: 2 });
    var spring = First("box(animate: {ease: \"spring\"}) { }");
    Check("animate: {ease} takes the default time", spring?.Props["animate"] is Dictionary<string, object?> sp && sp["ms"] is 300d && sp["ease"] as string == "spring");
    Check("animate: false on a box is no animation", First("box(animate: false) { }")?.Props.ContainsKey("animate") == false);
    Check("a chart eases unless told not to: animate: false stays", First("bars([{label: \"a\", value: 1}], animate: false)")?.Props["animate"] is false);
    var shape = First("box(width: 40, height: 40) { layer { rect(0, 0, w / 2, h, fill: accent, animate: true); arc(20, 20, 10, 0, 0.5, animate: {ms: 500, ease: \"linear\"}) } }");
    Check("a layer's shapes take animate:", shape?.Children[0].Children.All(c => c.Props["animate"] is Dictionary<string, object?>) == true);
    var noWarn = new DocSession(["box(animate: 200, appear: \"fade\") { }\nplot(animate: false) { series(\"a\", [0, 1], [1, 2]) }\npie([{label: \"a\", value: 1}], animate: true)"], null).Frame();
    Check("motion props are known: no warnings", noWarn.Warnings.Count == 0 && noWarn.Errors[0] is null, string.Join("; ", noWarn.Warnings) + noWarn.Errors[0]?.Message);
    Check("animate: a time out of range is an error saying the range", ErrorOf("box(animate: 0) { }")?.Contains("above 0 and up to 10000") == true, ErrorOf("box(animate: 0) { }") ?? "no error");
    Check("animate: an ease not known is an error naming the eases", ErrorOf("box(animate: {ease: \"bouncy\"}) { }")?.Contains("\"spring\"") == true, ErrorOf("box(animate: {ease: \"bouncy\"}) { }") ?? "no error");
    Check("animate: a field not known is an error", ErrorOf("box(animate: {ms: 200, delay: 3}) { }")?.Contains("has no delay") == true);
    Check("animate: \"fast\" is an error saying what it takes", ErrorOf("box(animate: \"fast\") { }")?.Contains("a time in ms") == true);
    Check("appear: a word not known is an error naming the ones there are", ErrorOf("box(appear: \"zoom\") { }")?.Contains("\"slide-up\"") == true, ErrorOf("box(appear: \"zoom\") { }") ?? "no error");
    Check("at: is [x, y]", ErrorOf("box(at: 4) { }")?.Contains("at is [x, y]") == true && ErrorOf("box(at: [1, \"a\"]) { }") is not null);
    Check("key: is a text or a number", ErrorOf("box(key: [1]) { }")?.Contains("key is a text or a number") == true);
    Check("turn: is a value, not a lambda", ErrorOf("box(turn: x => x) { }")?.Contains("turn is a value") == true);
    // What a frame holds does not depend on time: the same state draws the same frame.
    var still = new DocSession(["let n = state(\"n\", 0)\nbox(id: \"b\", animate: 300, shake: n) { text(\"{n}\") }"], null);
    var once1 = new System.Text.StringBuilder(); still.Frame().Blocks[0][0].WriteJson(once1);
    var once2 = new System.Text.StringBuilder(); still.Frame().Blocks[0][0].WriteJson(once2);
    Check("a frame with motion is the same frame drawn twice", once1.ToString() == once2.ToString());
}

Console.WriteLine($"{caseCount} cases; {passed} passed, {failed} failed");
return failed == 0 ? 0 : 1;

static object? FromJson(JsonNode? n) => n switch
{
    null => null,
    JsonObject o => o.ToDictionary(kv => kv.Key, kv => FromJson(kv.Value)),
    JsonArray a => a.Select(FromJson).ToList(),
    JsonValue v when v.TryGetValue<bool>(out var b) => b,
    JsonValue v when v.TryGetValue<double>(out var d) => d,
    JsonValue v => v.GetValue<string>(),
    _ => null,
};

static bool Same(JsonNode? expected, JsonNode? actual, out string why)
{
    why = "";
    switch (expected)
    {
        case null:
            if (actual is null) return true;
            why = $"expected nothing, got {actual.ToJsonString()}";
            return false;
        case JsonObject eo:
            if (actual is not JsonObject ao) { why = $"expected {eo.ToJsonString()}, got {actual?.ToJsonString()}"; return false; }
            foreach (var (k, v) in eo)
                if (!Same(v, ao[k], out var inner)) { why = $"{k}: {inner}"; return false; }
            foreach (var (k, _) in ao)
                if (!eo.ContainsKey(k)) { why = $"unexpected {k}: {ao[k]?.ToJsonString()}"; return false; }
            return true;
        case JsonArray ea:
            if (actual is not JsonArray aa || aa.Count != ea.Count) { why = $"expected {ea.ToJsonString()}, got {actual?.ToJsonString()}"; return false; }
            for (int i = 0; i < ea.Count; i++)
                if (!Same(ea[i], aa[i], out var inner)) { why = $"[{i}] {inner}"; return false; }
            return true;
        default:
            var ev = (JsonValue)expected;
            if (actual is not JsonValue av) { why = $"expected {ev.ToJsonString()}, got {actual?.ToJsonString()}"; return false; }
            if (ev.TryGetValue<double>(out var ed) && av.TryGetValue<double>(out var ad)) { if (Math.Abs(ed - ad) < 1e-9) return true; }
            else if (ev.ToJsonString() == av.ToJsonString()) return true;
            why = $"expected {ev.ToJsonString()}, got {av.ToJsonString()}";
            return false;
    }
}
