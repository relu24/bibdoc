---
bib: 1
title: bib widgets and components
width: wide
nav: true
data:
  tasks:
    - { id: t1, title: Draft the outline, owner: Ana, status: done }
    - { id: t2, title: Review the numbers, owner: Ben, status: open }
    - { id: t3, title: Send to the team, owner: Cleo, status: blocked }
  sales: [{ label: North, value: 42 }, { label: South, value: 31 }, { label: East, value: 18 }, { label: West, value: 9 }]
  weeks:
    - { name: Week 1, read: 3, run: 2, write: 1 }
    - { name: Week 2, read: 4, run: 1, write: 3 }
    - { name: Week 3, read: 2, run: 3, write: 2 }
---
# bib widgets and components

Every widget a `bib` block can draw, live. Each widget is a call: it draws where it is called
and returns a value. The Markdown source (`Ctrl+E`) shows each block's code, and the language
reference lists every widget's arguments.

## Text and figures

`heading`, `text`, `markdown`, `badge` and `divider` draw text. They return nothing.

```bib
heading("A heading")
text("Plain text, in the body's colour.")
text("Muted text, with tone: muted.", tone: muted)
markdown("Markdown works too: **bold**, *italic*, `code` and [links](https://bibmd.app).")
row(fit: true) {
  badge("neutral")
  badge("accent", tone: accent)
  badge("success", tone: success)
  badge("warning", tone: warning)
  badge("danger", tone: danger)
  badge("muted", tone: muted)
}
divider()
text("Under a divider.")
```

`stat` is a big number, `progress` a bar towards a maximum, `chips` small pills. A stat's
`delta` is a change in percent, drawn ▲ or ▼, and its `spark` a small line of values.

```bib
row {
  stat("Revenue", 48200, unit: "EUR", delta: 12.4, spark: [31, 35, 33, 38, 41, 40, 46, 48])
  stat("Growth", 12.4, unit: "%", tone: success)
  stat("Churn", 3.1, unit: "%", tone: danger, delta: -0.8)
}
progress("Done", 64)
progress("Tickets closed", 18, max: 25)
chips(["draft", "q4", "finance", "review"])
```

`kv` aligns labels and values. It takes a list of `{label, value}` records.

```bib
kv([
  {label: "Owner", value: "Ana"},
  {label: "Due", value: "Friday"},
  {label: "Budget", value: "12 000 EUR"},
])
```

`table` takes columns and rows. A cell written as `{badge, tone}` draws as a badge.

```bib
table(["Task", "Owner", "Status"],
  data.tasks.map(t => [t.title, t.owner,
    {badge: t.status, tone: t.status == "done" ? success : t.status == "blocked" ? danger : warning}]),
  widths: [3, 1, 1])
```

## Containers

`card` is a bordered panel with a title, subtitle, badge and a Markdown footer.

```bib
row {
  card("Plain card", subtitle: "A subtitle") { text("Anything goes inside.") }
  card("Accent card", tone: accent, badge: "new", badgeTone: accent, footer: "A *Markdown* footer") {
    stat("Score", 8.2)
  }
}
```

`section` puts a caption over a group. `row` shares its width equally, `row(fit: true)` gives
each child only what it needs, and `column` stacks.

```bib
section("A section") {
  row {
    column { text("Left, line one"); text("Left, line two", tone: muted) }
    column { text("Right, line one"); text("Right, line two", tone: muted) }
  }
}
```

`grid` makes equal cells and wraps.

```bib
grid(columns: 3) {
  for s in data.sales { card(s.label) { stat("Units", s.value) } }
}
```

In a `row`, a `box` given a px width gets it and the others share what is left, wrapping to
the next line where they do not fit. `page.width` is the width the block is drawn at: a size
that should follow the column (a board, a canvas) is worked out from it.

```bib
row {
  box(width: 160, height: 36, radius: 6, background: fade(accent, 0.2), padding: 8) { text("160 px", size: sm) }
  box(width: fill, height: 36, radius: 6, background: raised, padding: 8) { text("the rest of the line", size: sm) }
}
let side = Math.floor(Math.min(36, (page.width - 7 * 4) / 8))
box(dir: "row", gap: 4) {
  for i in range(8) { box(width: side, height: side, radius: 4, background: fade(accent, 0.15 + i * 0.1)) }
}
text("This block is {page.width} px wide, so each square is {side} px.", tone: muted, align: center)
```

`measureText` says how the reader's font draws a text, so a column in px can be as wide as its
names, and a row as tall as a name wrapped in it, at whatever size the page is read
(`page.fontSize`).

```bib
let names = ["Kick-off", "Information architecture", "Choose and set up the CMS"]
let col = min([page.width / 3, max(names.map(n => measureText(n, size: sm, weight: bold).width)) + 16])
for n in names {
  let h = max([28, measureText(n, size: sm, weight: bold, width: col - 16).height + 8])
  box(dir: "row", height: h, gap: 8) {
    box(width: col, padding: [4, 8], radius: 6, background: raised) { text(n, size: sm, weight: bold) }
    box(width: fill, height: h, radius: 6, background: fade(accent, 0.2))
  }
}
text("Body text here is {page.fontSize} px; the names' column is {round(col)} px.", tone: muted, size: sm)
```

`steps` is a numbered timeline. `phase` labels the first step of a phase.

```bib
steps {
  step(1, "Collect the data", status: "done", tone: success, who: "Ana", phase: "Prepare") { text("From the three regions.", tone: muted) }
  step(2, "Check the numbers", status: "in progress", tone: accent, who: "Ben") { text("Totals against last quarter.", tone: muted) }
  step(3, "Publish", status: "waiting", tone: muted, who: "Cleo", phase: "Ship") { text("To the whole team.", tone: muted) }
}
```

## Charts

`plot` draws its `series`, `dots`, `rule`s and `point`s on axes it works out; `bars` draws a
bar per item. A curve is one call however many points it has. Move the pointer over a plot to
read its series at that x.

```bib
let ts = [0, 1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 11, 12, 13, 14, 15, 16, 17, 18, 19, 20, 21, 22, 23, 24, 25, 26, 27, 28, 29, 30, 31, 32, 33, 34, 35, 36, 37, 38, 39, 40]
let k = slider("Growth rate", 0.1, 0.5, value: 0.25, step: 0.01)
let grown = ts.map(t => 100 / (1 + 99 * Math.exp(-k * t)))
let half = ts.find(t => grown[t] >= 50) ?? 40
plot(y: [0, 100], height: 200, xLabel: "week", yLabel: "% adopted") {
  series("adopted", ts, grown, fill: true)
  series("straight line", ts, ts.map(t => t * 2.5), tone: muted, width: 1.5)
  rule(y: 50, label: "half", tone: muted)
  point(half, grown[half], label: "week {half}")
}
bars(data.sales, unit: "units")
```

Series with the same `stack` add up, each filled from the one below; `bars(…, stack: true)`
lays an item's `parts` end to end. A `tone` may be a hex colour.

```bib
let ys = [0, 1, 2, 3, 4, 5, 6, 7, 8, 9, 10]
plot(height: 180, xLabel: "year", yLabel: "EUR") {
  series("Interest", ys, ys.map(y => y * 1400), tone: warning, stack: "paid")
  series("Principal", ys, ys.map(y => y * 900 + y * y * 90), stack: "paid")
}
bars(data.weeks.map(w => ({label: w.name, parts: [
  {label: "Read", value: w.read}, {label: "Run", value: w.run}, {label: "Write", value: w.write, tone: "#8E6BD8"}]})), stack: true)
```

`pie` draws slices of a whole, a donut with `hole:`, and a legend of values and shares;
`heatmap` a grid of cells shaded by value, column by column (a week a column, as GitHub's).

```bib
row {
  pie(data.sales, hole: 0.6, label: "{sum(data.sales, s => s.value)}\nunits", height: 140)
  pie([{label: "Rent", value: 1200}, {label: "Food", value: 450}, {label: "Other", value: 210}], height: 140, unit: "EUR")
}
let days = [0, 1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 11, 12, 13, 14, 15, 16, 17, 18, 19, 20, 21, 22, 23, 24, 25, 26, 27,
  28, 29, 30, 31, 32, 33, 34, 35, 36, 37, 38, 39, 40, 41, 42, 43, 44, 45, 46, 47, 48, 49, 50, 51, 52, 53, 54, 55]
heatmap(days.map(d => d % 9 == 4 ? null : (d * d + d) % 5), rows: 7, tone: success,
  labels: {x: ["Jan", "", "", "", "Feb"], y: ["Mon", "", "Wed", "", "Fri", "", ""]})
```

## Inputs

Inputs return their value, so what comes after them can use it.

```bib
let n = slider("Units", 1, 20, value: 5, step: 1)
let size = choice("Size", ["Small", "Medium", "Large"], value: "Medium")
let name = input("Name", placeholder: "Type a name")
let note = input("Note", multiline: true, placeholder: "A longer note")
let rush = toggle("Rush delivery", value: false)
let extras = checklist("Extras", ["Gift wrap", "Insurance", "Manual"], value: ["Insurance"])

card("What the inputs return", tone: accent) {
  kv([
    {label: "slider", value: str(n)},
    {label: "choice", value: size},
    {label: "input", value: name == "" ? "(empty)" : name},
    {label: "toggle", value: rush ? "true" : "false"},
    {label: "checklist", value: extras.length == 0 ? "(none)" : extras.join(", ")},
  ])
}
```

`list` draws rows; with `selectable: true` they get checkboxes. It returns `{selected, count}`.
`button` returns `{clicked}`, true only in the run of its click.

```bib
let picked = list("Tasks", selectable: true) {
  for t in data.tasks {
    item(t.id, t.title, subtitle: t.owner, badge: t.status,
      tone: t.status == "done" ? success : t.status == "blocked" ? danger : warning)
  }
}
text("{picked.selected.length} of {picked.count} picked", tone: muted)

let clicks = state("clicks", 0)
row(fit: true) {
  if button("Primary", style: primary).clicked { set("clicks", clicks + 1) }
  if button("Ghost", style: ghost).clicked { set("clicks", clicks + 1) }
  if button("Danger", style: danger).clicked { set("clicks", clicks + 1) }
  button("Disabled", disabled: true)
}
text("Buttons clicked: {clicks}", tone: muted)
```

A `choice` with `style: segmented` sets a few short options side by side. An input's value is
the state named by its key, so a button can `set` it: a preset.

```bib
let speed = choice("Speed", ["Slow", "Steady", "Fast"], style: segmented, value: "Steady")
let rate = slider("Rate", 0, 100, value: 40, step: 1)
row(fit: true) {
  if button("Preset: calm", style: ghost).clicked { set("Rate", 10) }
  if button("Preset: busy", style: ghost).clicked { set("Rate", 90) }
}
text("{speed} at {rate}", tone: muted)
```

`tabs` shows one panel at a time and returns the title of the tab that shows. Only that tab's
block runs.

```bib
let view = tabs("View") {
  tab("Summary") {
    grid(columns: 3) {
      stat("Total", fmt(1234567.5))
      stat("Compact", fmt(1234567.5, compact: true))
      stat("Change", fmt(4.25, sign: true), unit: "%")
    }
  }
  tab("By region") {
    table(["Region", "Sales"], data.sales.map(s => [s.label, fmt(s.value * 1000)]))
  }
}
text("Showing {view}. fmt() writes numbers as people read them.", tone: muted)
```

A `colour` input opens a picker and returns a hex; the colour builtins work from it.

```bib
let base = colour("Base colour", value: "#2f6fd0", swatches: ["#c2367a", "#2f8f5b", "#e39a00"])
let c = colourOf(base)
box(dir: "row", gap: 8) {
  for l in [92, 75, 55, 35, 20] {
    let fill = hsl(c.h, c.s, l)
    box(width: 64, height: 40, radius: 6, background: fill, padding: 6) { text(fill, size: sm, color: readable(fill)) }
  }
}
text("{base} on white: {fmt(contrast(base, "#ffffff"), 2)} : 1", tone: muted)
```

A table with an `id` and `sort: true` sorts by the head clicked, and keeps that sort by the head's
name, so it stays on its column when another width shows other columns; `page:` cuts it into pages,
and `height:` scrolls its rows under its heads.

```bib
let rows = data.sales.map(s => [s.label, s.value, {text: fmt(s.value * 120, currency: "USD"), value: s.value * 120}])
let t = table(["Region", "Orders", "Revenue"], rows, id: "regions", sort: true, page: 3, align: ["start", "end", "end"])
text("Sorted by {t.column ?? "nothing yet"}, page {t.page} of {t.pages}", tone: muted)
```

## Events

A box with an `id` answers the pointer: `clicked`, `rightClicked`, `hovered`, and `pressed` with
where the pointer is (`x`, `y`) and how far it moved (`dx`, `dy`). `key()` takes a key, and a
button's `key:` presses it. Each is true only in the run of its event, where `set` may run.

```bib
let lit = state("lit", [])
let flags = state("flags", [])
box(dir: "row", gap: 6) {
  for i in range(8) {
    let on = lit.includes(i)
    let cell = box(id: "cell-{i}", width: 40, height: 40, radius: 8, border: 1, borderColor: border,
      background: on ? accent : flags.includes(i) ? fade(warning, 0.5) : raised,
      hover: {borderColor: ink}, tip: "Cell {i + 1}: click, or right-click to flag")
    if cell.clicked { set("lit", on ? lit.filter(x => x != i) : [...lit, i]) }
    if cell.rightClicked { set("flags", flags.includes(i) ? flags.filter(x => x != i) : [...flags, i]) }
  }
}
let at = state("at", 0)
if key("right").pressed { set("at", min([at + 1, 7])) }
if key("left").pressed { set("at", max([at - 1, 0])) }
row(fit: true) {
  if button("Clear", key: "c", style: ghost).clicked { set("lit", []); set("flags", []) }
  text("{lit.length} lit, {flags.length} flagged; ← → move the marker: {at + 1}", tone: muted)
}
```

`clock(every:)` reads the time and draws again that often; `alarm(at)` rings once when its time
comes; `today()` is the date.

```bib
let now = clock(every: 0.1)
let ends = state("ends", null)
let left = ends == null ? 10 : max([0, ends - now])
box(dir: "row", gap: 16, align: center, height: 90) {
  box(width: 84, height: 84) {
    layer {
      arc(42, 42, 34, 0, 1, color: fade(accent, 0.2), width: 8)
      arc(42, 42, 34, 0, left / 10, color: accent, width: 8, cap: "round")
      label(42, 42, fmt(left, 1), align: center, size: lg)
    }
  }
  column {
    if button(ends == null ? "Start ten seconds" : "Again", style: primary, key: "space").clicked { set("ends", now + 10) }
    text("Today is {fmtDate(today(), "dddd D MMMM")}. Rang {state("rang", 0)} times.", tone: muted)
  }
}
if alarm(ends).rang { set("rang", state("rang", 0) + 1) }
```

## Motion

The program says where things are; the renderer eases between. `animate:` on a box eases its place,
size and colours, on a shape its numbers; `turn:`, `shake:` and `pulse:` run once when their value
changes; `appear:` brings a box in, and takes it out when it is no longer drawn; `at:` places a box
over the others. Charts ease to new values by themselves.

```bib
let m = state("motion", {wide: false, flipped: false, wrong: 0, toast: false, n: 2})
row(fit: true) {
  if button("Grow").clicked { set("motion", {...m, wide: !m.wide}) }
  if button("Turn the card").clicked { set("motion", {...m, flipped: !m.flipped}) }
  if button("A wrong answer").clicked { set("motion", {...m, wrong: m.wrong + 1}) }
  if button(m.toast ? "Hide the toast" : "Show a toast").clicked { set("motion", {...m, toast: !m.toast}) }
  if button("Step").clicked { set("motion", {...m, n: (m.n + 1) % 6}) }
}
box(dir: "row", gap: 16, align: center, height: 100) {
  box(id: "grow", width: m.wide ? 200 : 100, height: 60, radius: 10, padding: 10,
      background: m.wide ? accent : raised, animate: {ms: 400, ease: "spring"}) { text(m.wide ? "wide" : "narrow") }
  box(id: "flash", width: 150, height: 90, radius: 12, border: 1, padding: [30, 12], align: center,
      borderColor: m.flipped ? accent : border, background: m.flipped ? fade(accent, 0.1) : raised,
      turn: m.flipped, animate: {ms: 420, ease: "in-out"}) {
    text(m.flipped ? "Fe, 26" : "Iron", size: lg, weight: bold)
  }
  box(id: "answer", padding: [10, 14], radius: 10, border: 1.5, borderColor: m.wrong > 0 ? danger : border,
      shake: m.wrong) { text("{m.wrong} wrong", color: m.wrong > 0 ? danger : muted) }
  box(width: 84, height: 84) {
    layer {
      arc(42, 42, 34, 0, 1, color: fade(accent, 0.2), width: 8)
      arc(42, 42, 34, 0, m.n / 5, color: accent, width: 8, cap: "round", animate: 500)
    }
  }
}
box(width: fill, height: 40, radius: 8, background: fade(muted, 0.1)) {
  box(key: "dot", at: [8 + m.n * 48, 8], width: 24, height: 24, radius: 12, background: accent, animate: 400)
}
bars(data.sales.map((b, i) => ({...b, value: b.value * (1 + ((i + m.n) % 3) / 2)})))
if m.toast {
  box(dir: "row", gap: 8, padding: [8, 12], radius: 10, background: fade(success, 0.16), appear: "slide-up") {
    text("Saved", color: success, weight: bold)
    text("the toast slides up, and fades as it goes", tone: muted)
  }
}
```

## Your own pieces

What no widget draws is built from the primitives `box`, styled `text` and `layer` (with
`rect`, `circle`, `line`, `label`, `arc` and `path`), wrapped in a `fn`.

```bib
fn bar(label, value, top, tone: accent) {
  box(dir: "row", gap: 12, align: center) {
    box(width: 80) { text(label, size: sm, color: muted) }
    box(width: fill, height: 12, radius: 6, background: fade(tone, 0.14)) {
      layer { rect(0, 0, w * value / top, h, fill: tone, radius: 6) }
    }
    box(width: 40) { text(str(value), size: sm, face: mono) }
  }
}

fn pill(label, tone: muted) {
  box(padding: [2, 8], radius: 9999, background: fade(tone, 0.16)) { text(label, size: sm, color: tone) }
}

let top = max(data.sales.map(s => s.value))
card("Units by region", subtitle: "A bar chart from box and layer") {
  for s in data.sales { bar(s.label, s.value, top, tone: s.value == top ? success : accent) }
}

box(dir: "row", gap: 8) { pill("custom"); pill("pill", tone: accent); pill("widget", tone: success) }

box(width: fill, height: 120, radius: 8, background: raised, border: 1, borderColor: border) {
  layer {
    line(0, h / 2, w, h / 2, color: faint, width: 1)
    circle(w / 4, h / 2, 30, fill: fade(accent, 0.3), color: accent, width: 2)
    rect(w / 2 - 30, h / 2 - 30, 60, 60, fill: fade(success, 0.3), radius: 8)
    circle(w * 3 / 4, h / 2, 30, color: danger, width: 3)
    label(w / 2, h - 12, "rect, circle, line and label in a layer", size: sm, color: muted, align: center)
  }
}

let done = slider("Done", 0, 1, value: 0.68, step: 0.01)
box(dir: "row", gap: 16) {
  box(width: 120, height: 120) {
    layer {
      arc(w / 2, h / 2, 48, 0, 1, color: border, width: 10)
      arc(w / 2, h / 2, 48, 0, done, width: 10, cap: "round")
      label(w / 2, h / 2, "{round(done * 100)}%", size: lg, weight: bold, align: center)
    }
  }
  box(width: fill, height: 120, radius: 8, background: raised) {
    layer {
      path([[24, 30], [w / 2, 30], [w / 2, h - 30], [w - 40, h - 30]], color: ink, width: 1.5, arrow: "end")
      path([[w - 70, 20], [w - 58, 32], [w - 70, 44], [w - 82, 32]], fill: danger, closed: true)
      line(w * 0.3, 0, w * 0.3, h, color: warning, width: 2, dash: [5, 4])
      label(w * 0.3 + 6, 14, "today", size: sm, color: warning)
    }
  }
}
```
