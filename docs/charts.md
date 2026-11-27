# Charts: `plot`, `bars`, `pie` and `heatmap`

**Status:** built: the interpreter and bibmd draw all of them. The epidemic showcase is rewritten with
`plot` (below). Stacks, `pie`, `heatmap`, `stat`'s `delta` and `spark`, hex tones, the plot's hover,
and `arc`, `path` and dashes in a layer followed from the ten tools in bibmd's `samples/tools`
(their `gaps/` notes: the loan calculator, the habit tracker, the dashboard, the focus timer, the Gantt chart).

## Why

bib has no chart. A document that plots draws one from primitives: a `box` with a `layer`, a
`line` per segment of every curve, a `line` and a `label` per tick. The twelve showcase
documents on bibmd.app (about 3,000 lines of bib) are mostly that:

- 548 primitive calls (`line` 143, `box` 126, `label` 122, `circle` 79, `layer` 53, `rect` 25)
  against 105 `stat`s, the most used widget;
- 24 `fn`s of their own, most of them axes, ticks and curves written again in each document;
- a curve costs about 50 steps a segment, so plots ate the 200,000-step budget: the epidemic
  page kept 20% headroom only by sampling every fourth day, gradient descent ran out until
  its grid shrank, Fourier stopped at 20 terms where its artifact has 40, and the tuning page
  moved a curve into its front matter;
- `w` and `h` cannot be mixed or compared, so plots fixed their height in px and scaled y by
  hand; log axes were each worked out again.

What they drew was the same few things: lines through computed points, an area under one,
dots, a horizontal or vertical rule with a note (a hospital's capacity, the day of the peak),
a marked point ("you are here"), and bars. The diagrams (an orbit, a light clock, a tree)
are each their own picture and stay in layers.

## `plot`

```bib
plot(x: [0, 300], y: [0, 1], height: 220, xLabel: "day", yLabel: "share of the city") {
  series("Susceptible", days, s, tone: accent)
  series("Infectious", days, i, tone: danger, fill: true)
  series("Recovered", days, r, tone: success)
  rule(x: peakDay, label: "peak, day {peakDay}")
  rule(y: 1 / r0, label: "S = 1/R₀", tone: muted)
  point(today, i[today], label: "today")
}
```

- **`plot(x:, y:, height:, xLabel:, yLabel:, log:)`** is a container. `x` and `y` are the
  axes' ranges, `[min, max]`; left out, they fit what is drawn. `log: "x"`, `"y"` or `"xy"`.
  Ticks are chosen by the renderer (1, 2, 5 × 10ⁿ, about six to an axis) and written with
  `fmt`. `height` is px (220 by default); the width is the plot's room.
- **`series(label, xs, ys, tone:, fill:, width:)`** a line through the points (`xs[i]`,
  `ys[i]`); `fill: true` shades down to the x axis. Up to 2,000 points.
- **`dots(label, xs, ys, tone:, r:)`** points without a line (data, a sample).
- **`rule(x: | y:, label:, tone:)`** a line across the plot at that value, with a note.
- **`point(x, y, label:, tone:)`** one marked point with a note.

A plot with two or more labelled series draws its legend. A renderer may show the values
under the pointer; that is drawing, not state, so it stays out of the language.

**The budget.** Drawing costs no steps: a series is one call, however many points it has.
What the document computes for it still does, so a curve of 300 points costs its `map` and
nothing more, against some 15,000 steps drawn segment by segment today.

**The frame.** `{type: "plot", x, y, log, …, children: [{type: "series", label, xs, ys, …}]}`.
bibmd draws it on bibui's `DrawContext` (paths, text); the HTML renderer as SVG.

## `bars`

```bib
bars(data.sales, unit: "EUR")                           // [{label, value, tone?}]
bars(harmonics, dir: "column", max: 1, height: 160)     // a spectrum: bars standing up
```

**`bars(items, unit:, max:, dir:, height:)`** a bar per item of `{label, value, tone?}`,
the value written at its end with `fmt`. `dir: "row"` (the default) lays them across, as
the agent window's `bars` block does; `dir: "column"` stands them up under their labels.
`max` defaults to the largest value. It is not a container and returns nothing.

## Stacks, `pie`, `heatmap`

```bib
plot(xLabel: "year") {
  series("Interest", years, interest, tone: warning, stack: "money")   // from the axis
  series("Principal", years, principal, stack: "money")               // from the top of Interest
}
bars(weeks.map(w => ({label: w.name, parts: w.habits})), stack: true)  // parts: [{label, value, tone?}]
pie([{label: "Principal", value: 420000}, {label: "Interest", value: 535687, tone: warning}],
    hole: 0.6, label: "56%\ninterest")
heatmap(done, rows: 7, tone: habit.color, labels: {x: months, y: ["Mon", "", "Wed", "", "Fri", "", ""]})
```

- **`series(…, stack: "name")`**: series sharing a stack add up point by point, so they share
  their xs (an error otherwise). Each is a band from the top of the one before it to its own top,
  filled nearly opaque, so the bands do not blend as overlapping fills did. The y axis fits the
  sum; the hover shows each series' own value.
- **`bars(items, stack: true)`**: an item is `{label, parts: [{label, value, tone?}]}`, its parts
  end to end and its total written after it. A part without a tone takes the tone its label took
  before, so "Read" is one colour in every bar, and the legend lists the part labels.
- **`pie(items, hole:, height:, label:, unit:)`**: slices from the top, clockwise, a sliver between
  them; `hole` is a share of the radius (0 a pie, 0.6 a donut), `label` is written in the hole, its
  first line large. The legend gives each value with `fmt` and its share in percent; it stands
  beside the pie, or under it where the width is short.
- **`heatmap(values, columns:, rows:, tone:, max:, labels:, gap:)`**: square cells, column by column
  (value `i` in column `i / rows`, row `i % rows`, as GitHub draws a year of contributions), each
  shaded from a faint tint of the tone at 0 to the tone at `max`; `null` is an empty cell. The width
  sets the cell, 28 px at most. A habit tracker's four years of 365 days drew some 2,200 `rect`s,
  half the step budget; four heatmaps now cost what computing their values costs.
- **`tone:`** on any of them, and on series, dots and a stat, is a tone or a hex colour.
- **`stat(label, value, delta:, spark:)`**: `delta` a change in percent drawn ▲ green or ▼ red
  beside the number, `spark` a list drawn as a small line under it.

## Under the pointer

bibmd draws a cursor at the x of the series nearest the pointer and a tip listing each series'
label and its y there (written with `fmt`). It is drawing, not state: the document does not see it,
and there is no prop. A plot whose series have different xs lists those with a point at that x.

## In a layer: `arc`, `path`, dashes

```bib
box(width: 140, height: 140) { layer {
  arc(w / 2, h / 2, 56, 0, 1, color: border, width: 12)
  arc(w / 2, h / 2, 56, 0, done, width: 12, cap: "round")         // a progress ring
} }
path([[x1, y1], [mx, y1], [mx, y2], [x2, y2]], color: ink, width: 1.5, arrow: "end")
path([[cx, cy - 9], [cx + 9, cy], [cx, cy + 9], [cx - 9, cy]], fill: danger, closed: true)
line(x, 0, x, h, color: warning, width: 2, dash: [4, 3])
```

Angles are turns (0 the top, clockwise), as a progress is a share. A path's points take `w` and `h`
as the other shapes do: `[w / 2, h - 10]` is a point whose place is worked out when the box is drawn.
A focus timer's ring was 72 short `line`s; a Gantt chart's arrows five `line`s each, its diamonds 17,
its dashed today line 40.

## What it replaces in the showcases

| Document | Today | With charts |
|---|---|---|
| Fourier | wave, overshoot curve (log x), spectrum | `plot` + `series`; `plot(log: "x")`; `bars(dir: "column")` |
| Epidemic | S/I/R, beds against capacity, final size | `plot` with three `series`, `fill`, `rule(y:)` |
| Base rates | positive predictive value against prevalence (log x) | `plot(log: "x")`, `point` |
| Relativity | γ against speed, survival against altitude | `plot`, `point` |
| Gradient descent | loss over steps (log y), the bumpy loss | `plot(log: "y")`; `plot` with two `point`s |
| Tuning | waveforms, roughness, harmonics | `plot` + `series`; `rule(x:)` per ratio |
| Voting | first choices, Borda points | `bars` |
| Orbits | speed over an orbit, phase angle over days | `plot`, `rule(y:)`, `point` |
| Evolution | genotype shares, selection, eight drifting populations, the race (log x y) | `plot` with `series` each |
| Sourdough | baker's percentages, the rise | `bars`; `plot` + `rule(y:)` + `point` |

The diagrams stay as layers: the orbits and the transfer ellipse, the light clock and
spacetime, the infection tree, the frequency tree, the circle of fifths, the voting graph,
the heat map, the crumb.

## The epidemic page, before and after

`bibmd/samples/explainers/03-epidemic.bib.md` drew three charts by hand; it now draws them
with `plot`. The infection tree stays a layer: it is a diagram.

| | By hand | With `plot` |
|---|---|---|
| Lines of bib | 241 | 178 |
| Lines in the three chart blocks | 155 | 108 |
| `fn`s of its own (frame, axes, curve) | 3 | 0 |
| Primitives in the chart blocks | 13 calls, most in loops over every point | 0 |
| Points a curve is drawn through | every 4th day (76) | every day (301) |
| Steps, as it opens | 140,855 | 125,705 |
| Steps, by hand at every day | 194,095 (97% of the budget) | |

The charts read the same, with their numbers inside the plot and a legend where the page
had a row of badges; the bed axis is written by `fmt` (12,000), where the page wrote its own
thousands. Two things the rewrite showed:

- **A band is missing.** The page shaded the days the measures last; with `plot` it marks
  where they start and end with `rule(x:)`. `band(x: [from, to], label:)` (and `y:`) is the
  next mark to add.
- **Drawing is no longer the cost; building lists is.** What is left of the 125,705 steps
  is almost all the simulation: `days.reduce((acc, d) => [...acc, next], …)` copies the list
  every day, some 45,000 elements copied for a 300-day run, three runs a frame. An append that does not
  copy, or a `scan(list, f, start)` that returns every step of a fold, would take most of it.

## Open

- **Heat maps over x and y.** Gradient descent drew a 28 × 16 grid of `rect`s over two axes.
  `heatmap` draws cells, not axes; a `grid(xs, ys, values)` mark in a plot is left out until a
  second document needs one.
- **Hover as state.** A document cannot read what the pointer is over (`plot(…)` returning
  `{hovered}`), nor click a cell of a heatmap. Not until events (`two-layers.md`).
- **Dates on an axis.** bib has no dates; a series over days uses day numbers. When dates
  arrive (`proposal.md`, number and date formatting), `x` takes them.
- **Clicking a point** to set state, as a slider does. Not until events (`two-layers.md`).
- **Colours past the six tones** for a ninth series. The tones, faded, have been enough.

## Steps

1. The interpreter: the five calls, their props and their frame, with conformance cases.
2. bibmd draws them; one showcase (the epidemic) is rewritten with them, and its step count
   and length are compared with today's.
3. The reference and the widgets page teach them; the remaining showcases follow.
