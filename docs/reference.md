# bib: a reference for writing documents

What a writer, person or agent, needs to write a `.bib.md` that runs: the language as the
interpreter in `src/BibDoc` runs it today, the widgets, and the mistakes that recur.
`proposal.md` is the reasoning and the evidence; `two-layers.md` the design of the
primitives, of which part is built (marked below). Where they and this page differ, this
page says what runs.

**Check what you write:** `md FILE.bib.md --check` (bibmd) runs every block headless,
prints each error at its line in the file, and clicks each button once to say what it
would do. Exit 1 on an error. Write, check, fix.

## A document

````markdown
---
bib: 1
title: Which supplier for the pilot run
width: wide
data:
  vendors:
    - { name: Northwind, price: 41000, quality: 8 }
    - { name: Fabrikam, price: 45250, quality: 6 }
effects: [respond, send]
---
# Which supplier for the pilot run

Prose is ordinary Markdown.

```bib
let w = slider("Quality weight", 0, 10, value: 5, step: 1)
let score = v => round(v.quality * w / 10, 1)
let best = max(data.vendors.map(score))

row {
  for v in data.vendors {
    card(v.name, tone: score(v) == best ? accent : neutral) {
      stat("Score", score(v))
      stat("Price", v.price, unit: "EUR")
    }
  }
}

let pick = choice("Pick", data.vendors.map(v => v.name))
if button("Choose", style: primary).clicked { respond(vendor: pick) }
```
````

- **Every `bib` block of a file is one program**, run top to bottom, every frame. A `let`
  at the top level of one block is seen by the blocks after it.
- **`data:`** in the front matter is the input, read as `data`. A fenced block with the
  info string `bib data` holds YAML whose keys are added to `data` (a key given twice is
  an error); it draws nothing.
- **`effects:`** lists what a click may do: `respond`, `send`, `call` or a tool's name.
  A host refuses an effect the list doesn't name.
- bibmd also reads `width: wide | full | <px>`, `nav: true`, `locked: true`.
- **`page.width`** is the width in px a `bib` block is drawn at, as the host lays it out: bibmd's
  reading column (some 730 on a desktop, 400 on a phone), the canvas a plugin gives it. A host
  that says nothing gives 732. A new width (a window resized, a phone turned) runs the program
  again, so a frame is the same however often it is drawn. Use it where a size in px should
  follow the column: a board's cells, a canvas, a chart's columns, or fewer columns on a phone.
  The widgets wrap at any width without it.

  ```
  let cell = Math.floor(Math.min(36, (page.width - 8) / 9))   // nine cells across, 36 px at most
  let wide = page.width >= 560                                 // room for the extra columns
  ```

  `md FILE --check` runs a document at its default width and again at `page.width` 400,
  and says what fails there.
- **`page.fontSize`** is the px size of the body text the host draws a block's text in: the
  reader's size in bibmd (Ctrl+= and Ctrl+- change it), a note's font in a plugin. A host that
  says nothing gives 15. Like `page.width`, it is given before the run, and a new size runs the
  program again.
- **`measureText(s, size:, weight:, face:, width:)`** says how the host draws a text, from its
  own fonts: **`{width, height, lines}`**, in px. `size:`, `weight:` and `face:` are `text()`'s
  (`sm`, `lg`, a px number; `bold`; `mono`); with `width:` it wraps there as `text()` in a box
  of that width does (`width` is then its widest line), without it the text is one line. It is
  the same throughout a run. Use it where a size in px must hold text whatever the reader's
  font: a column as wide as its widest name, a row as tall as its name wrapped. A host without
  fonts (`--check`) estimates.

  ```
  let LEFT = min([page.width / 3, max(tasks.map(t => measureText(t.name, size: sm).width)) + 24])
  let rowH = tasks.map(t => max([34, measureText(t.name, size: sm, width: LEFT - 24).height + 6]))
  ```

## Statements

```
let x = expr                 a name, in the current block
x = expr                     reassign a name a let declared (locals may change within a frame)
if cond { … } else if c { … } else { … }
for v in list where cond { … }          inside, `index` is v's position
fn name(a, b, tone: muted) { … }        may draw, may `return` a value; params can have defaults
widget(args) { … }                       a container and the block inside it
// comment   /* comment */
```

- **A `let` inside `{ }` (a card, row, if, for) is local to it.** To use a value after the
  container, declare it before and assign it inside:

  ```
  let units = 0
  card("Batch") { units = slider("Units", 1, 4, step: 1) }
  stat("Total", units * 900, unit: "g")
  ```

- No `while`, no recursion, no clock, no I/O, and randomness only from a seed (`random(seed, i)`).
  A frame has a budget of 200,000 steps for the whole document (every block together; one
  `line(…)` costs some 50). `for` runs over a list that exists: `for i in range(4)`. It also has a
  budget of 4,000,000 values built and gone through (list items, record fields, characters of
  text): `[...acc, x]` in a `reduce` over 300 items takes some 45,000. A block that runs out
  fails alone: the blocks after it start with what it started with.
- A statement ends at a newline or `;`, except where the line obviously continues: after an
  operator, `?`, `:`, `=>`, `,` or an open bracket, or before a line starting with `.`, `?`,
  `:`, `&&`, `||`, `??`, an operator but `-`, `)` or `]`. A line starting with `-` is a
  statement of its own (`-x` can start one): end the line above with the `-` instead.

## Expressions

A pure subset of JavaScript.

- Values: numbers, strings, `true`/`false`, `null`, lists `[a, ...xs]`, records
  `{ a: 1, b, ...other }`, lambdas `v => v.price`, `(a, b) => { let s = a + b; return s }`: a lambda's body holds only `let` and `return` (no `if`,
  no reassigning: use `? :`, or a `fn`). A lambda that returns a record puts it in
  parentheses: `t => ({id: t.id})`. Numbers may have an exponent: `3.156e7`.
- Operators: `+ - * / %`, `== != === !==` (all compare by value), `< <= > >=`, `&& || !`,
  `??`, `a ? b : c`, `a.b`, `a?.b`, `a[i]`. Member access on null gives null.
- **Strings:** `"…"` or `'…'`, with `{expr}` interpolated: `"Total: {total} EUR"`.
  Quotes inside `{…}` are fine: `"{n == 1 ? "item" : "items"}"`. A literal brace is `\{`
  (not `{{`). Backtick strings interpolate `${expr}`. `\n` is a newline.
- **List methods:** `map filter find findIndex some every includes indexOf join slice
  concat reverse sort reduce flatMap length`, and `sum(fn?)`, `count(fn?)`. Callbacks get
  `(item, index, list)`.
- **String methods:** `length includes startsWith endsWith toUpperCase toLowerCase trim
  split slice replace`; numbers: `toFixed`.
- **Globals:** `count(list)`, `sum(list, fn?)`, `min(list)`, `max(list)`, `round(x, digits?)`,
  `abs floor ceil`, `unique(list)`, `str(x)`, `num(s)`, `Math.round/floor/ceil/abs/min/max`,
  `Math.sqrt/pow/exp/log/log10/log2/sin/cos/tan/asin/acos/atan/atan2/hypot/sign`, `Math.PI`, `Math.E`
  (there is no `**`: write `Math.pow`),
  `Object.keys/values/entries`, `Infinity`, `fade(colour, alpha)`, `range(n)` and `range(a, b, step?)`
  (`range(4)` is `[0, 1, 2, 3]`, `range(2, 10, 3)` is `[2, 5, 8]`). Dates, seeded randomness and
  colours: the tables below.
- **`fmt(x, digits?, compact:, sign:, currency:, unit:)`** writes a number as people read it: `fmt(1234567.5)` is
  `1,234,567.5` (up to two decimals, trailing zeros dropped), `fmt(2, 2)` is `2.00`,
  `fmt(8123456, compact: true)` is `8.1M` (k, M, B, T), `fmt(4.25, sign: true)` is `+4.25`.
  `currency:` keeps two decimals: `fmt(2654.69, currency: "USD")` is `$2,654.69` (`$ £ €` for
  USD, GBP, EUR, before; any other code after: `1,200.00 DKK`). `unit:` goes after:
  `fmt(12.5, unit: "kg")` is `12.5 kg`, `fmt(40, unit: "%")` is `40%`. It
  returns text: compute with the number, `fmt` it where it is shown.
- **Dates are text, `"YYYY-MM-DD"`**, so they compare, sort and print as they are. A date that
  is not one (`"2026-02-30"`, `"27/11/2026"`) is an error saying what is wrong. There is no
  today: put it in `data:` until the host gives it.

  | Call | Returns |
  |---|---|
  | `date(y, m, d)` | the date; a month or day past the end carries over: `date(2026, 13, 1)` is `"2027-01-01"`, `date(2026, 3, 0)` the last of February. `date(s)` checks `s` |
  | `addDays(d, n)`, `addMonths(d, n)` | `n` days or months on (back, if `n` is below 0); `addMonths` keeps the day or takes the month's last: `addMonths("2026-01-31", 1)` is `"2026-02-28"` |
  | `daysBetween(a, b)` | `b` minus `a`, in days |
  | `weekday(d)` | 1 Monday … 7 Sunday |
  | `dateParts(d)` | `{year, month, day, weekday, yearDay}` |
  | `fmtDate(d, pattern)` | `fmtDate(d, "ddd D MMM YYYY")` is `"Mon 16 Nov 2026"`. `YYYY YY MMMM MMM MM M DD D dddd ddd` (English names); text in `[brackets]` is kept as it is: `"[Due] D MMM"` |
  | `workdays(d, n, skip:)` | the date `n` working days after `d`, Saturdays, Sundays and the dates in `skip` passed over |

- **Randomness comes from a seed**, so a frame draws the same every time and everywhere: put the
  seed in state, and a "New" button sets another.

  | Call | Returns |
  |---|---|
  | `random(seed, i?)` | a number in [0, 1); the seed is a number or text, `i` picks the i-th of the seed's numbers |
  | `shuffle(list, seed)` | the list in an order of the seed's |
  | `sample(list, n, seed)` | `n` different items (all, if the list has fewer): `shuffle(list, seed).slice(0, n)` |

- **Colours are text, `"#rrggbb"`** (`"#rgb"` is read too). A role such as `accent` has no hex
  here: `colourOf(accent)` is null, and the others say it is not a colour.

  | Call | Returns |
  |---|---|
  | `hsl(h, s, l)`, `rgb(r, g, b)` | the hex; hue in degrees, saturation and lightness 0-100, channels 0-255 |
  | `colourOf(c)` (or `colorOf`) | `{r, g, b, h, s, l, hex}`, or null when `c` is not a colour |
  | `mix(a, b, t)` | `t` of the way from `a` to `b` (0 to 1), in sRGB |
  | `lighten(c, n)`, `darken(c, n)` | `n` points more or less lightness, hue and saturation kept |
  | `luminance(c)`, `contrast(a, b)` | WCAG 2: 0 to 1, and a ratio from 1 to 21 (4.5 is AA for text) |
  | `readable(bg)` | `"#000000"` or `"#ffffff"`, whichever reads better on `bg` |

- **Lists and records never change.** `push`, `pop`, `shift`, `unshift`, `splice` are
  errors: build a new one, `xs = [...xs, x]`.
- **Tone and style names are constants**, written bare: `neutral muted success warning
  danger accent primary ghost`, and the colour and style words below. `tone: danger` and
  `tone: "danger"` are the same.

## Widgets

A widget is a call: it draws where it is called and returns a value. Positional arguments
first, in the order shown, named after. An unknown named argument is a warning.
`widgets.bib.md` draws every one of them, live.

**Text and figures** (return null)

| Call | Notes |
|---|---|
| `heading(text)`, `text(text, tone:)`, `markdown(text)`, `badge(text, tone:)`, `divider()` | `text` takes the style props too (below) |
| `stat(label, value, unit:, tone:, delta:, spark:)` | a big number; `delta: 12.4` draws ▲ +12.4% in green (▼ in red below 0), `spark: [3, 5, 4, 8]` a small line of the values under it |
| `progress(label, value, max:)` | `max` defaults to 100 |
| `kv(items)` | **items is a list of `{label, value}` records**. The labels take what the longest value leaves (two fifths to three of the line); a label or value longer than its column wraps |
| `table(columns, rows, widths:, align:, height:)` | `rows` is a list of lists of cells; a cell `{badge: "open", tone: warning}` draws as a badge, `{text: "$4.10", value: 4.1, background: fade(warning, 0.2), color: danger}` as text on a colour (`value` is what it sorts by); `widths: [1, 2, 2]`; `align: ["start", "end"]` puts a column's text at its end (numbers); `height: 400` scrolls the rows under the heads, which stay. A cell wraps at its column's width between words, and a word longer than the column is broken. A column is never narrower than its longest word (48 to 140 px): when they do not fit side by side, the table keeps those widths and scrolls sideways in its box, as a code block does: an edge with more beyond it fades, a thin bar under it shows where it is, and the wheel, Shift+wheel, a drag across it or the bar scroll it |
| `table(…, id:, sort: true, page: 10)` | a table that sorts or pages is an input: a click on a head sorts by that column (again, the other way; empty cells last), and it draws 10 rows a page with Back and Next. Returns **`{sort, desc, page, pages, column}`** (`sort` the column's index, `column` its head, `page` from 1). The sort is kept by the column's head, so a document that shows other columns at another `page.width` keeps it on that column, and sorts nothing while that head is not shown; `set("orders", {sort: "Revenue", desc: true, page: 1})` moves it, by a head or by an index (`sort: 2`) |
| `chips(items, tone:)` | small mono pills, wrapping |

**Containers** (take a `{ block }`, return null)

| Call | Notes |
|---|---|
| `card(title, subtitle:, icon:, tone:, badge:, badgeTone:, footer:)` | `footer` is Markdown |
| `section(title)` | a captioned group |
| `row { }`, `row(fit: true) { }`, `column { }` | a row shares its width equally, as many to a line as fit at 240 px each (on a phone, one under another); a `box` given a px `width` gets that width, and the others share what is left of its line (a box with `width: fill` from 160 px, or its `minWidth:`), the rest wrapping to the next line; a box wider than the whole row keeps its width and runs past the column's edge, visibly, never cut. `fit` gives each child only what it needs, wrapping onto lines; a caption stays over its control |
| `grid(columns: 3) { }` | equal cells, wrapping |
| `steps { step(n, title, status:, tone:, who:, phase:) { … } }` | a numbered timeline; `phase` labels the first step of each phase |

**Charts** (return null; drawing them costs no steps, only computing their numbers does)

```
plot(x: [0, 300], y: [0, 100], height: 300, xLabel: "day", yLabel: "% of the city", log: "x") {
  series("Infectious", days, infected, tone: danger, fill: true, width: 3)
  dots("Measured", xs, ys, tone: warning, r: 3)
  rule(y: 40, label: "S = 1/R₀")        // or rule(x: 45, …): a line across, with a note
  point(45, 23, label: "peak")          // one marked point
}
bars([{label: "North", value: 42}, {label: "South", value: 31, tone: warning}], unit: "EUR")
bars(harmonics, dir: "column", max: 1, height: 160)
bars(weeks.map(w => ({label: w.name, parts: [{label: "Read", value: w.read}, {label: "Run", value: w.run}]})), stack: true)
pie([{label: "Principal", value: 420000}, {label: "Interest", value: 535687, tone: warning}], hole: 0.6, label: "56%\ninterest")
heatmap(done, rows: 7, tone: "#4FA88B", labels: {x: months, y: ["Mon", "", "Wed", "", "Fri", "", ""]})
```

| Call | Notes |
|---|---|
| `plot(x:, y:, height:, xLabel:, yLabel:, log:) { … }` | `x`, `y`: `[min, max]`, else they fit what is drawn; ticks are chosen and written with `fmt`. `log: "x" \| "y" \| "xy"`. `height` px, 220 by default. Two or more labelled series draw a legend, with `xLabel` at the end of its line; where they do not fit on one line, the legend wraps and `xLabel` has a line of its own |
| `series(label, xs, ys, tone:, fill:, width:, stack:)` | a line through (`xs[i]`, `ys[i]`), 2,000 points at most; `fill: true` shades it down to the axis. Without a tone the series take accent, warning, success, danger, muted in turn. A point that is not a number breaks the line. Series with the same `stack: "name"` add up, each filled from the one below (fill implied); they need the same xs |
| `dots(label, xs, ys, tone:, r:)` | points without a line |
| `rule(x: \| y:, label:, tone:)` | a line across the plot at that value |
| `point(x, y, label:, tone:)` | a marked point |
| `bars(items, unit:, max:, dir:, height:, stack:, animate:)` | a bar per `{label, value, tone?}`, its value written with `fmt`; `dir: "column"` stands them up. With `stack: true` an item is `{label, parts: [{label, value, tone?}]}`: its parts end to end, a legend of the part labels under it. A label longer than its column (a third of the width at most) wraps |
| `pie(items, hole:, height:, label:, unit:)` | a slice per `{label, value, tone?}` from the top, clockwise; `hole: 0.6` makes a donut and `label:` is written in the hole (a `\n` starts a smaller line). A legend beside it gives each value (`fmt`) and its share. `height` px, 160 by default |
| `heatmap(values, columns:, rows:, tone:, max:, labels:, gap:)` | a grid of square cells shaded from faint to `tone` by value up to `max` (the largest by default); `null` is an empty cell. Column by column, as GitHub's contributions: value `i` is in column `i / rows`, row `i % rows`. `rows` 7 by default, `columns` as many as the values need; `labels: {x: [...], y: [...]}` names columns and rows (`""` for none). Cells are as large as the width allows, 28 px at most; `gap` 3 px |

**Charts ease to new values**: when its inputs change, a `bars`' bars, a `pie`'s slices and a
`plot`'s lines and dots move to the new numbers over 0.4 s (the axes and the written numbers are
the new ones at once). `animate: false` turns it off, `animate: 800` or `{ms, ease}` sets it (see *Motion*).
`series`, `dots`, `rule` and `point` go only inside a `plot`. Drawing points is free: plot
every one you compute rather than sampling to save steps. A **`tone:`** on a series, dots, a bar, a part,
a slice or a heatmap is a tone name or a hex colour (`tone: "#D9A441"`, `tone: habit.color`).
Moving the pointer over a plot shows a cursor at the nearest x and each series' value there.

**Inputs** (return their value; identified by label, or `id:` when two share a label)

| Call | Returns |
|---|---|
| `slider(label, min, max, value:, step:)` | the number (`min` by default). Use `step: 1` for whole numbers |
| `choice(label, options, value:, style:)` | the picked option (the first by default). `style: segmented` draws the options side by side in one outline, for a few short ones; where they are wider than the column, bibmd draws them as a list of radio buttons |
| `input(label, value:, multiline:, placeholder:)` | the text |
| `toggle(label, value:)` | `true` / `false`; a label longer than the line wraps beside the switch |
| `checklist(label, options, value:)` | the ticked options (a list) |
| `colour(label, value:, swatches:)` (or `color`) | the picked colour, `"#rrggbb"` (black by default): a swatch that opens a picker of a square, a hue strip, the `swatches` given and a hex field |
| `list(label, selectable:) { item(id, title, subtitle:, badge:, tone:) … }` | **`{selected, count}`**: the ticked item ids and how many items were drawn. Not a list |
| `button(label, style: primary \| ghost \| danger, disabled:)` | **`{clicked}`**: true only in the run of its click |
| `tabs(label, value:) { tab(title) { … } … }` | the title of the tab that shows (the first until one is picked). **Only that tab's block runs**, so what the others compute is not there: compute it before `tabs` |

## Effects

`respond(field: value, …)`, `send(text)` and `call("server.tool", arg: value, …)` are the
only things a document does to the world. They run **only inside the branch a click made
true**:

```
let picked = list("Inbox", selectable: true) { for m in data.mail { item(m.id, m.subject) } }
if button("Archive", disabled: picked.selected.length == 0).clicked {
  call("mail.archive", ids: picked.selected)
}
```

An effect anywhere else is an error the first time the document draws. A disabled button
never clicks. A button is told apart by its `id:`, or else by its label and how many buttons
of that label came before it, so a `button("Open")` in each card of a loop is a separate button.

`copy(text)` puts text on the reader's clipboard and `download(name, text)` saves it as a file
(in Downloads, or the browser's download). They are the reader's own, so a host runs them, and a
document need not list them in `effects:`; like the others, they run only in an event's run.

## Events

A click is one event; these are the others. Each is true only in the run of its event, and
in that run `set` and the effects may run, as in a click's branch.

```
let c = box(id: "cell-{i}", width: 32, height: 32, background: raised,
  hover: {borderColor: ink}, tip: "Row {r}, column {k}")       // a box with an id answers the pointer
if c.clicked { set("open", [...open, i]) }
if c.rightClicked { set("flags", [...flags, i]) }
if c.pressed { set("px", paint(px, c.x, c.y)) }   // held down, and each move while held: paint, drag
if c.released { set("start", start + round(c.dx / dayW)) }   // let go: a drag ends
if key("right").pressed { set("pos", pos + 1) }  // a key the document asks for
if button("Undo", key: "ctrl+z").clicked { … }   // a button with a key: the key clicks it
if changed("Search") { set("page", 1) }          // the reader changed that input
let now = clock(every: 1)                        // seconds since 1970; drawn again every second
if alarm(state("endsAt", null)).rang { … }       // once, when that time comes
```

| Call | Returns |
|---|---|
| `box(id:, …)` | **`{hovered, clicked, rightClicked, pressed, released, x, y, dx, dy}`**: `x`, `y` where the pointer is in the box, `dx`, `dy` how far it has moved since it went down (null outside its events). `hovered` is true while the pointer is over the box, during a drag too: the column a card is dropped on is the hovered one. A box inside another answers first, and the boxes with an id around it hear the same event (as in a page), with `x`, `y` in their own terms: a card dragged by its title is the card's drag. `hover: {background, borderColor}` and `tip:` (a tooltip) are drawn for a box with an id |
| `key(name)` | **`{pressed}`**. The document takes only the keys it names, and the page keeps the rest. Names: a letter or digit, `space`, `enter`, `escape`, `tab`, `backspace`, `delete`, `left`, `right`, `up`, `down`, `home`, `end`, `pageup`, `pagedown`, `f1`…, with `ctrl+`, `alt+`, `shift+` (`"Ctrl+Z"` and `"ArrowLeft"` are read as `ctrl+z` and `left`) |
| `button(…, key:, id:)` | `key:` a key that clicks it; `id:` tells it apart from buttons of the same label |
| `changed(label)` | true in the run after the reader changed that input |
| `clock(every:)` | the time, in seconds since 1970 (`every` 1 by default, 0.016 at least): the document runs again that often. One run reads one time, however often it calls it |
| `today()` | the date, `"YYYY-MM-DD"`, as the reader's clock has it |
| `alarm(at)` | **`{rang}`**: true once, in a run of its own, when the time `at` (seconds since 1970) comes. `alarm(null)` is none |

A drop: remember the press in a state, and on the release read which target is hovered.

```
let dropped = false
let over = null
for col in cols {
  let c = box(id: "col-{col}", …) {
    for card in cards where card.col == col {
      let k = box(id: "card-{card.id}", …) { text(card.title) }
      if k.pressed { set("moving", card.id) }
      if k.released { dropped = true }
    }
  }
  if c.hovered { over = col }
}
if dropped && over != null { set("cards", cards.map(k => k.id == state("moving", null) ? {...k, col: over} : k)) }
```

## Motion

The program says where things are each frame; the renderer eases between frames. A document never
sees a value in between, an easing costs no steps (the program is not run again while it moves),
and a frame is the same however far an easing has got. A reader who asks the system for less
motion gets every change at once.

```
box(id: "card", width: open ? 320 : 160, background: open ? accent : raised, animate: 300) { … }
box(id: "card", turn: flipped, animate: {ms: 420, ease: "in-out"}) { … }    // turns over when flipped changes
if shown { box(appear: "pop") { text("Saved") } }                           // pops in, and out when it goes
box(id: "c{i}", pulse: isOpen, shake: wrong)                                // once, each time the value changes
box(width: 200, height: 12) { layer { rect(0, 0, w * done, h, fill: accent, animate: 300) } }
box(id: "board") { …; box(at: [x - 20, y - 16], width: 230) { text(card.title) } }   // over the rest
```

| Prop | What it does |
|---|---|
| `animate: 300` or `{ms: 300, ease: "out" \| "in-out" \| "linear" \| "spring"}` | on a box: when its place, its `width`/`height` in px, `background`, `borderColor`, `opacity` or `radius` change, they ease to the new ones; `true` is 300 ms, `"out"`. On `rect`, `circle`, `line`, `arc`, `label`, `path`: its numbers (`w * share` too) and colours ease, so a bar grows and a ring drains smoothly. On a chart: see *Charts* |
| `appear: "fade" \| "pop" \| "slide-up" \| "slide-down" \| "slide-left" \| "slide-right"` | the box comes in so when it is first drawn, and goes out the same way when the program stops drawing it: it stays drawn, in its place, while it leaves (it does not answer the pointer then). With `animate:`, at that pace |
| `turn: value` | when `value` changes, the box turns over about its upright middle: it narrows to edge on showing what it showed before, and widens showing what it shows now. A flashcard: `turn: flipped` |
| `shake: value`, `pulse: value` | when `value` changes, the box shakes sideways, or grows a little and settles, once. Not when it is first drawn |
| `key: "…"` | what makes a box without an `id` the same box from frame to frame (below) |

**What makes a box the same box.** A box eases from where it was only if the renderer knows it as
the same box: by its `id`, else its `key:`, else its place in the tree (the 3rd child of the 2nd
box of block 1). A place changes when a box is added or removed before it, so a box in a list whose
items come and go needs an `id` or a `key:` (`key: item.id`). A chart is the nth of its kind in its
block. A box moving to another parent (a card dropped on another column) keeps its `id`, and slides
there. A box slides only when it moves inside its block: a block that moves as a whole (the window
resized, text added above) moves it at once.

## State

```
let step = state("wizard", 1)               // a named value: 1 until set
if button("Next", disabled: step == 3).clicked { set("wizard", step + 1) }
if step == 1 { input("Name") }
if step == 3 { text("Thanks, {value("Name")}") }   // an input's value, drawn or not
```

`set` runs only in an event's run (a click's branch, or another event's: see Events), as the effects do.
`value(key, default)` gives `default` while the input has never been set. State lasts while the document is open.

**An input's value is the state named by its key**, so `set` moves an input and `value` reads
one: a preset is a button that sets a slider.

```
let terms = slider("Terms", 1, 40, value: 5, step: 1)
if button("Just the first").clicked { set("Terms", 1) }
```

## Your own pieces: `fn` and `slot`

```
fn pill(label, tone: muted) {
  box(padding: [2, 8], radius: 9999, background: fade(tone, 0.16)) { text(label, size: sm, color: tone) }
}

fn rows(items) {
  for x in items { box(dir: "row", gap: 8) { text(x.name, width: fill); slot(x) } }
}
rows(data.people) { pill(it.role, tone: accent) }   // the caller's block, drawn at slot(x), with `it` = x
```

A `fn` may draw, `return` a value, or both. Lambdas compute and never draw. A `fn` may not
call itself.

## Primitives: `box`, styled `text`, `layer` (built)

```
box(dir: "row", gap: 8, padding: [6, 10], radius: 8, background: raised, border: 1, borderColor: border) {
  text("Hello", size: lg, weight: bold)
}
```

- **`box`** (all props named): `dir: "row"` or `"column"` (the default), **quoted**: bare
  `row` and `column` are the widgets of those names, `gap`, `padding` (px, `[v, h]`,
  `[top, right, bottom, left]`), `width`/`height` (px, `fill`, `fit`, `"50%"`),
  `align: start | center | end` (across), `justify: start | center | end | between`
  (along), `wrap: true`, `background`, `border`, `borderColor`, `radius`, `opacity`,
  `shadow: low | high`, `hover: {background, borderColor}`, `at: [x, y]`, `scroll: true`, `minWidth`, and the
  motion props (`animate`, `appear`, `turn`, `shake`, `pulse`, `key`: see *Motion*).
  In a row with `wrap: true`, a child with `width: fill` is set at its `minWidth` (160 px when not
  given) to find a line it fits on, beside the fixed children before it, and then takes what that
  line has left. In a column box with `align: center`, a text wraps at the box's width and each of
  its lines is centred.
  `at: [x, y]` takes the box out of its parent's flow and places it that many px from the
  parent's top left corner, drawn over the parent's other children (a drag image under the pointer).
  A box with no block is a spacer. There is no `margin`: use the parent's `gap` and `padding`.
- **`text(s, …)`**: `size: sm | md | lg | xl | display | px`, `weight: regular | bold |
  italic`, `face: body | display | mono`, `color`, `wrap: false`, `align: start | center | end`
  (each wrapped line at the start, middle or end of the width), `caps: true`,
  `width: fill` (only `fill`: for a fixed column, put the text in `box(width: 120) { … }`).
- **`layer { … }`** inside a box draws under its children. **In a layer, `w` and `h` are
  the box's laid-out size**, so a shape can follow the box: give the box a size (or
  `width: fill`) and draw in proportions of `w` and `h`, not in fixed pixels. Shapes:
  `rect(x, y, w, h, fill:, color:, width:, radius:)`, `circle(cx, cy, r, fill:, color:, width:)`,
  `line(x1, y1, x2, y2, color:, width:, dash:)`, `label(x, y, text, size:, color:, align:)`,
  `arc(cx, cy, r, from, to, color:, width:, cap:)`, `path(points, color:, width:, fill:, closed:, arrow:, dash:)`;
  positions and sizes are positional, `width:` is the stroke's.
  - **`arc`** strokes a circle's arc, its angles in **turns**: 0 is the top, 0.25 the right, going
    clockwise, so a progress ring is `arc(cx, cy, r, 0, done)`. `color` is the accent unless given;
    `cap: "round"` (quoted) rounds its ends, `"butt"` (the default) or `"square"`.
  - **`path`** goes through `points`, a list of `[x, y]`: `closed: true` joins the last to the
    first, `fill:` fills it, and it is stroked when it has a `color:` or no `fill:`. `arrow: "end"`,
    `"start"` or `"both"` puts an arrowhead there.
  - **`dash: [on, off]`** (on a line or a path) dashes the stroke, px of line and of gap. A label's `y` is the middle of its
  line, and `align: start | center | end` puts its start, middle or end at `x`. Everything is
  clipped to the box. `w` and `h` take `+ - * /` with numbers (and `+ -` with themselves),
  nothing else: not `min`, `max`, `round`, `Math` or a comparison. To compute with the size,
  give the box one in px. A path's points take the same: `[[0, h], [w / 2, 0], [w, h]]`.

  ```
  fn bar(label, value, top, tone: accent) {
    box(dir: "row", gap: 12, align: center) {
      box(width: 100) { text(label, size: sm, color: muted) }
      box(width: fill, height: 12, radius: 6, background: fade(tone, 0.14)) {
        layer { rect(0, 0, w * value / top, h, fill: tone, radius: 6) }
      }
      box(width: 48) { text(str(value), size: sm, face: mono) }
    }
  }
  ```

- **Colours:** a role, `ink muted faint surface raised border accent success warning
  danger`, bare or quoted (but not `text`, which is the widget: write `ink`); a faded role, `fade(accent, 0.15)`; or a hex string `"#D9A441"` (the same in
  light and dark: prefer roles).
- **Not built yet:** `draw(w, h)` (bibmd does not draw it: use a box with a `layer`),
  `class:` and `styles:`, `theme:`, `borderLeft`.
- **Accepted but not drawn by bibmd yet** (no error, no effect): `shadow`, `hover` on a box without an `id`,
  `scroll`; `align: end` and `justify: end`; a `width` of `fit` or `"50%"` (it fills); a
  `height` of `fill`, `fit` or `"50%"` (it fits its children). Give sizes in px.

## Mistakes that recur

| Written | Instead |
|---|---|
| `let shown = list(…) { … }` then `shown.length` | `shown.selected.length`, or `shown.count` |
| `xs.push(x)` | `xs = [...xs, x]` (with `let xs = []` before) |
| `let v = slider(…)` inside `card { }`, used after it | `let v = 0` before the card, `v = slider(…)` inside |
| `respond(…)` at the top level, or after `if picked` | inside `if button("…").clicked { }` |
| `box(dir: row)`, `color: text` | `dir: "row"`, `color: ink`: a widget's name is a function, not a word (`--check` warns) |
| `badge("x", tone: "red")`, `tone: error` | a tone name: `danger`, `warning`, `success`, `accent`, `muted` |
| `kv({Owner: "Ana"})` or `kv([["Owner", "Ana"]])` | `kv([{label: "Owner", value: "Ana"}])` |
| `"{{literal}}"` | `"\{literal}"` |
| `t => {id: t.id}` | `t => ({id: t.id})`: a `{` after `=>` starts a body |
| `Math.random()` | `random(seed, i)`, with the seed in state |
| colour maths by hand: hex digits, HSL, luminance | `hsl`, `colourOf`, `mix`, `contrast`, `readable` |
| a day count and a month table by hand | `addDays`, `daysBetween`, `weekday`, `fmtDate`, `workdays` |
| `for i in [0, 1, 2, 3, 4]`, a count written out | `for i in range(5)` |
| `fn` calling itself | a loop over the data |
| a slider without `step:` meant for counts | `step: 1` |
| `max(...xs)` | `max(xs)` |
| `draw(240, 120) { … }` | `box(width: 240, height: 120) { layer { … } }` |
| a row of buttons and `state` to pick one of a few | `choice(…, style: segmented)`; for panels of content, `tabs { tab(…) { … } }` |
| a lambda that puts commas in thousands | `fmt(x)` |
| a `box` with a `layer` of `line`s, `label`s and ticks for a curve | `plot { series(…) }`: a curve is one call, and its axes are drawn |
| a donut of many short `line`s, a grid of `rect`s, bars drawn rect by rect to stack them | `pie(…, hole: 0.6)`, `heatmap(…)`, `bars(…, stack: true)`: one call each, free to draw |
| `arc(cx, cy, r, 0, 270)` (degrees) | turns: `arc(cx, cy, r, 0, 0.75)` |
| a dashed line as a loop of short `line`s, an arrowhead of two more | `line(…, dash: [4, 3])`, `path(points, arrow: "end")` |
| `slider("w(AA)", …)` and `slider("w(aa)", …)` | one input: labels and ids are compared without case, spaces or punctuation; give each an `id:` that differs in letters (`--check` warns) |
| `min([w, 100])`, `w < 200`, `Math.sqrt(w)` in a layer | a box with a size in px, and that number |
| a column or row sized for names by counting letters, or a name with `wrap: false` in a px box | `measureText(name, size:, width:)`: the host's fonts, whatever size the reader reads at |
| a `clock(every: 0.016)` and a state stepped each frame to move something | `animate:` on the box or the shape: the renderer eases, the program says where it ends |
| a card that turns by swapping its content, a "wrong" that only changes colour | `turn: flipped`, `shake: wrongCount` |
| a box in a `for` with `animate:` but no `id` or `key:` | `key: item.id`, so it is the same box when the list changes |

## Examples

- `bibmd/samples/vendor-choice.bib.md`: inputs, cards, a checklist that gates a button, `respond` and `send`.
- `bibmd/samples/sourdough.bib.md`: a long notebook; sliders in cards, `grid`, `steps`, charts drawn in layers.
- `bibdoc/samples/steps-from-primitives.bib.md`: a `steps` widget rewritten from `box`, `text`, `layer` and `slot`.
- `bibdoc/tests/conformance/cases/*.json`: short documents (`source`) with what they must do.
