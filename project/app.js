"use strict";

const $ = id => document.getElementById(id);
const icon = name => '<svg aria-hidden="true"><use href="#' + name + '"/></svg>';
const format = n => n.toLocaleString("en-US");
const start = "rnbqkbnrpppppppp" + ".".repeat(32) + "PPPPPPPPRNBQKBNR";
const pieces = { K:"♚", Q:"♛", R:"♜", B:"♝", N:"♞", P:"♟" };
const modes = {
  explorer: {
    title: "Multiset explorer", label: "Arrangement",
    sub: "Explore the one-to-one mapping between arrangements and integers.",
    presets: { AABB: "AABB", AABC: "AABC", BANANA: "BANANA" },
    initial: "ABBA", preset: "AABB"
  },
  puzzle: {
    title: "Tile puzzle", label: "Puzzle board",
    sub: "Match the target in every row by swapping neighbouring tiles.",
    initial: "BADCDCABACBD"
  },
  chess: {
    title: "Chessboard", label: "Piece placement",
    sub: "Explore all placements of a fixed set of pieces, including illegal positions.",
    presets: { Start: start, Endgame: ".".repeat(6) + "k" + ".".repeat(29) + "K" + ".".repeat(21) + "R" + ".".repeat(5) },
    initial: start, preset: "Start"
  }
};

let mode, config, space, cakebread, dictionary, current, id, selected, palette;
let solution, timer, batchStarted = false;
const proofCache = new Map();

function benchmark(inventory) {
  const count = 2048;
  const samples = [];
  let state = inventory;
  for (let i = 0; i < count; i++) {
    const a = [...state];
    for (let j = a.length - 1; j > 0; j--) {
      const k = (i * 131 + j * 17) % (j + 1);
      [a[j], a[k]] = [a[k], a[j]];
    }
    samples.push(a.join(""));
    state = a.join("");
  }
  const pr = new Permuradix(inventory), lex = new DictionaryOrder(inventory);
  const measure = (name, codec) => {
    const t = performance.now();
    let checksum = 0n;
    for (const text of samples) {
      const n = codec.rank(text);
      checksum ^= n;
      if (codec.unrank(n) !== text) throw new Error(name + " round trip failed");
    }
    const elapsed = performance.now() - t;
    return { name, ms: elapsed, ns: elapsed * 1e6 / count, checksum };
  };
  const rows = [measure("Permuradix / Cakebread", pr), measure("Lexicographic dictionary", lex)];
  const hartStart = performance.now();
  let hartChecksum = 0n;
  for (const text of samples) hartChecksum ^= pr.hartRank(text);
  const hartMs = performance.now() - hartStart;
  rows.push({ name: "Hart-compatible rank", ms: hartMs, ns: hartMs * 1e6 / count, checksum: hartChecksum });
  return { count, rows };
}

function showBenchmark() {
  const dialog = $("benchmarkDialog"), results = $("benchmarkResults"), status = $("benchmarkStatus");
  results.hidden = true;
  const inventory = $("benchmarkInventory").value;
  if (!inventory || [...inventory].length > 64) {
    status.textContent = "Enter between 1 and 64 Unicode symbols.";
    dialog.showModal();
    return;
  }
  status.textContent = `Running the same 2,048 arrangements from ${inventory.length}-symbol inventory…`;
  dialog.showModal();
  setTimeout(() => {
    try {
      const result = benchmark(inventory);
      results.innerHTML = "<table><thead><tr><th>Approach</th><th>Work</th><th>ns / arrangement</th></tr></thead><tbody>" +
        result.rows.map(row => `<tr><td>${row.name}</td><td>${row.name === "Hart-compatible rank" ? "rank only" : "rank + unrank + round-trip check"}</td><td>${row.ns.toFixed(0)}</td></tr>`).join("") +
        "</tbody></table><small>All rows used the same prepared inventory and input arrangements. Hart decoding is not included because the browser currently has no independent Hart unrank implementation.</small>";
      results.hidden = false;
      status.textContent = `Completed ${result.count.toLocaleString()} verified arrangements for ${inventory.length} symbols.`;
    } catch (error) { status.textContent = error.message; }
  }, 20);
}

function miniature(text) {
  const row = document.createElement("span");
  row.className = "mini";
  for (const letter of text) {
    const cell = document.createElement("span");
    cell.textContent = letter;
    cell.className = "colour" + palette.get(letter);
    row.append(cell);
  }
  return row;
}

function chooseMode(name) {
  stopPlayback();
  mode = name;
  config = modes[name];
  document.body.dataset.mode = mode;
  for (const button of document.querySelectorAll("nav button")) {
    button.setAttribute("aria-pressed", button.dataset.mode === name);
  }
  $("title").textContent = config.title;
  $("subtitle").textContent = config.sub;
  $("boardLabel").textContent = config.label;
  $("solve").hidden = mode !== "puzzle";
  $("facts").hidden = mode === "puzzle";
  $("mapping").hidden = mode !== "explorer";
  $("order").hidden = mode === "puzzle";
  $("comparison").hidden = mode === "explorer";
  prepare(config.initial, config.preset, config.saved);
  if (mode === "puzzle" && !batchStarted) buildTable();
}

function selectOrder(useDictionary) {
  config.dictionary = useDictionary;
  space = useDictionary ? dictionary : cakebread;
  $("cakebreadOrder").setAttribute("aria-pressed", !useDictionary);
  $("dictionaryOrder").setAttribute("aria-pressed", useDictionary);
}

function prepare(text, preset, saved) {
  cakebread = new Permuradix(text);
  dictionary = new DictionaryOrder(text);
  selectOrder(config.dictionary === true);
  config.initial = text;
  config.preset = preset;
  palette = new Map([...new Set(text)].sort().map((key, i) => [key, i % 6]));
  $("presets").replaceChildren();
  if (config.presets) {
    for (const [label, value] of Object.entries(config.presets)) {
      const button = document.createElement("button");
      button.textContent = label;
      button.setAttribute("aria-pressed", label === preset);
      button.onclick = () => prepare(value, label);
      $("presets").append(button);
    }
    const button = document.createElement("button");
    button.innerHTML = icon("edit") + (mode === "chess" ? "Paste FEN" : "Custom");
    button.setAttribute("aria-pressed", preset === "custom");
    button.onclick = openEditor;
    $("presets").append(button);
  } else {
    $("presets").append("Target row", miniature("ABCD"));
  }
  $("scrub").max = String(space.size > 100001n ? 100000n : space.size - 1n);
  $("scrub").disabled = $("random").disabled = space.size === 1n;
  $("last").textContent = format(space.size - 1n);
  $("width").textContent = space.bits + (space.bits === 1 ? " bit" : " bits");
  $("width").title = "Minimum fixed width with known symbol counts";
  $("facts").replaceChildren();
  const distinct = palette.size;
  for (const [value, name] of [[space.length, mode === "chess" ? "Squares" : "Symbols"],
    [distinct, "Distinct"], [space.size, "Permutations"]]) {
    const stat = document.createElement("div");
    const count = document.createElement("strong");
    count.textContent = format(value);
    if (value > 999999999n) {
      const digits = String(value);
      count.title = count.textContent;
      count.textContent = "≈ " + digits[0] + "." + digits.slice(1, 3) + " × 10";
      const exp = document.createElement("sup");
      exp.textContent = digits.length - 1;
      count.append(exp);
    }
    stat.append(count, name);
    $("facts").append(stat);
  }
  if (mode === "explorer") prepareProof(text);
  else comparison();
  setBoard(saved ?? text);
}

function setBoard(text, fromInput = false) {
  const next = space.rank(text);
  if (space.unrank(next) !== text) throw new Error("Round trip failed");
  current = config.saved = text;
  id = next;
  selected = null;
  const cells = [...current];
  const board = $("board");
  const chess = mode === "chess";
  const cols = chess ? 8 : mode === "puzzle" ? 4 : cells.length > 8 ? Math.min(8, Math.ceil(cells.length / Math.ceil(cells.length / 8))) : cells.length;
  board.style.setProperty("--cols", cols);
  board.classList.toggle("packed", cols > 5);
  board.replaceChildren();
  cells.forEach((letter, i) => {
    const cell = document.createElement("button");
    cell.dataset.index = i;
    cell.setAttribute("aria-pressed", "false");
    if (chess) {
      const name = "abcdefgh"[i % 8] + (8 - Math.floor(i / 8));
      cell.className = "squareCell " + ((i + Math.floor(i / 8)) % 2 ? "dark " : "") +
        (letter === letter.toUpperCase() ? "white" : "black");
      cell.textContent = pieces[letter.toUpperCase()] || "";
      cell.title = name;
      cell.setAttribute("aria-label", name + " " + (letter === "." ? "empty" : letter));
    } else {
      cell.textContent = letter;
      cell.className = "tile colour" + palette.get(letter);
      cell.setAttribute("aria-label", letter + ", position " + (i + 1));
    }
    cell.onclick = event => selectCell(i, event.detail === 0);
    board.append(cell);
  });
  hint();
  $("error").hidden = true;
  $("verified").hidden = false;
  $("rank").removeAttribute("aria-invalid");
  if (!fromInput) $("rank").value = String(id);
  resizeID();
  $("back").disabled = $("first").disabled = id === 0n;
  $("forward").disabled = $("last").disabled = id === space.size - 1n;
  const max = space.size - 1n;
  $("scrub").value = max ? String((id * BigInt($("scrub").max) + max / 2n) / max) : "0";
  $("scrub").style.setProperty("--fill", (Number($("scrub").value) / (Number($("scrub").max) || 1)) * 100 + "%");
  $("scrub").setAttribute("aria-valuetext", String(id));
  const bits = $("bits");
  bits.replaceChildren();
  bits.classList.toggle("compact", space.bits > 12);
  bits.classList.toggle("long", space.bits > 24);
  if (space.bits === 0) bits.textContent = "Only one arrangement";
  else if (space.bits > 24) bits.textContent = id.toString(2).padStart(space.bits, "0").match(/.{1,8}/g).join(" ");
  else for (const bit of id.toString(2).padStart(space.bits, "0")) {
    const digit = document.createElement("span");
    digit.className = bit === "1" ? "one" : "";
    digit.textContent = bit;
    bits.append(digit);
  }
  if (mode === "explorer") renderMap();
  if (mode === "puzzle") updateMoves();
}

function resizeID() {
  const field = $("rank");
  field.className = space.bits > 40 ? "long" : field.value.length > 7 ? "medium" : "";
  field.style.height = "auto";
  field.style.height = field.scrollHeight + "px";
}

function hint() {
  $("hint").textContent = selected === null ?
    (mode === "puzzle" ? "" : mode === "chess" ? "Select two squares to swap their contents." :
      space.size === 1n ? "There is only one possible arrangement." : "Select any two tiles to swap them.") :
    (mode === "puzzle" ? "Choose a horizontal or vertical neighbour." : "Select a second tile or click again to cancel.");
}

function selectCell(i, keyboard) {
  stopPlayback();
  if (selected === null || selected === i) {
    selected = selected === null ? i : null;
  } else if (mode === "puzzle" && !Puzzle.edges.some(([a,b]) => a === Math.min(i, selected) && b === Math.max(i, selected))) {
    selected = i;
  } else {
    exchange(i, selected);
    if (keyboard) $("board").children[i].focus();
    return;
  }
  [...$("board").children].forEach((cell, k) => cell.setAttribute("aria-pressed", k === selected));
  hint();
}

function exchange(i, j) {
  const letters = [...current];
  [letters[i], letters[j]] = [letters[j], letters[i]];
  setBoard(letters.join(""));
  if (!matchMedia("(prefers-reduced-motion: reduce)").matches) {
    const a = $("board").children[i], b = $("board").children[j];
    const dx = a.offsetLeft - b.offsetLeft, dy = a.offsetTop - b.offsetTop;
    for (const [cell, sign] of [[a,-1], [b,1]]) {
      cell.animate([{ transform: "translate(" + dx*sign + "px," + dy*sign + "px)" }, { transform: "translate(0)" }],
        {duration: 215, easing: "ease-out"});
    }
  }
}

function jump(value, fromInput = false) {
  stopPlayback();
  if (value < 0n || value >= space.size) return;
  setBoard(space.unrank(value), fromInput);
  if (id !== value) throw new Error("ID mismatch");
}

function prepareProof(text) {
  const counts = new Map();
  for (const c of text) counts.set(c, (counts.get(c) || 0) + 1);
  const factors = [...counts.values()].filter(v => v > 1).sort((a,b) => b-a).map(v => v + "!");
  $("formula").textContent = space.length + "!" + (factors.length ? " ÷ (" + factors.join(" × ") + ")" : "") +
    " = " + format(space.size);
  $("mapTitle").textContent = space.size > 6n ? "Permutation browser" : "All permutations";
  $("pages").hidden = space.size <= 6n;
  const coverage = $("coverage");
  if (space.size <= 5000n) {
    const key = [...text].sort().join("");
    if (!proofCache.has(key)) {
      const seen = new Set(), hart = new Set();
      if (dictionary.size !== cakebread.size) throw new Error("Different inventory sizes");
      for (let n = 0n; n < space.size; n++) {
        const seq = cakebread.unrank(n);
        const other = cakebread.hartRank(seq);
        if (cakebread.rank(seq) !== n || dictionary.unrank(dictionary.rank(seq)) !== seq ||
            seen.has(seq) || other < 0n || other >= space.size || hart.has(other)) {
          throw new Error("Mapping is not one-to-one");
        }
        seen.add(seq);
        hart.add(other);
      }
      proofCache.set(key, true);
    }
    coverage.innerHTML = icon("verified") + format(space.size) + " IDs each <i></i> 0 gaps <i></i> 0 collisions";
  } else {
    coverage.textContent = "Showing 6 consecutive IDs";
  }
}

function renderMap() {
  const base = id / 6n * 6n;
  const startID = space.size > 6n && base + 6n > space.size ? space.size - 6n : base;
  $("before").disabled = startID === 0n;
  $("after").disabled = startID + 6n >= space.size;
  $("list").replaceChildren();
  for (let n = startID; n < startID + 6n && n < space.size; n++) {
    const button = document.createElement("button");
    const text = space.unrank(n);
    button.setAttribute("aria-pressed", n === id);
    const label = document.createElement("span");
    label.textContent = "ID " + n;
    const other = document.createElement("span");
    other.className = "hart";
    const alt = config.dictionary ? "Cakebread " + cakebread.rank(text) : "Dictionary " + dictionary.rank(text);
    other.append(alt, document.createElement("br"), "Hart " + cakebread.hartRank(text));
    const word = document.createElement("strong");
    word.textContent = text;
    button.append(space.length <= 6 ? miniature(text) : word, label, other);
    button.onclick = () => { jump(n); $("list").querySelector('[aria-pressed="true"]').focus({preventScroll:true}); };
    $("list").append(button);
  }
}

function comparison() {
  const puzzle = mode === "puzzle";
  const chart = $("comparison");
  chart.innerHTML = '<div class="heading"><h2>' + (puzzle ? "Solution table" : "Placement size") +
    '</h2><strong>' + (puzzle ? "45.4× smaller" : space.bits + " bits") + '</strong></div>';
  const rows = puzzle ? [["2 bits per tile", "16 MiB", 100], ["Permutation ID", "360.94 KiB", 100 * Puzzle.size / 2 ** 24]]
    : [["4 bits per square", "256 bits", 100], ["Permutation ID", space.bits + " bits", space.bits * 100 / 256]];
  for (const [name, size, width] of rows) {
    chart.insertAdjacentHTML("beforeend", '<div class="metric">' + name + '<b>' + size +
      '</b></div><div class="track"><div style="width:' + width + '%"></div></div>');
  }
  const note = document.createElement("p");
  note.textContent = puzzle ?
    "One byte per address holds the minimum swaps. Dense IDs use 369,600 addresses instead of 16,777,216." :
    "The decoder needs the piece counts. Side to move, castling, en passant and history are excluded.";
  chart.append(note);
  const detail = document.createElement("p");
  detail.className = "detail";
  detail.textContent = puzzle ? (solution ? "All 369,600 layouts solved locally." : "Building the solution table…") :
    "An estimated 4.82 × 10⁴⁴ legal chess positions would require 149 bits at fixed width.";
  if (!puzzle) detail.innerHTML += ' <a target="_blank" rel="noopener" href="https://github.com/peterosterlund2/texel/blob/master/doc/numlegal.md">Source</a>';
  chart.append(detail);
}

function buildTable() {
  batchStarted = true;
  const builder = Puzzle.build();
  function tick() {
    const result = builder.next();
    if (result.done) {
      solution = result.value;
      if (mode === "puzzle") { updateMoves(); comparison(); }
    } else setTimeout(tick, 0);
  }
  setTimeout(tick, 0);
}

function updateMoves() {
  const moves = solution?.[Number(id)];
  $("moves").textContent = solution ? (moves ? moves + (moves === 1 ? " swap left" : " swaps left") : "Solved!") : "Solving…";
  $("auto").innerHTML = timer ? icon("pause") + "Pause" : icon("play") + "Solve";
  $("step").disabled = !moves || !!timer;
  $("auto").disabled = !moves;
}
function stopPlayback() {
  clearInterval(timer);
  timer = null;
  if (mode === "puzzle") updateMoves();
}
function step() {
  const pair = Puzzle.bestMove(current, solution);
  if (pair) exchange(...pair);
  if (solution[Number(id)] === 0) stopPlayback();
}

function openEditor() {
  const chess = mode === "chess";
  $("customTitle").textContent = chess ? "Paste a chess position" : "Custom symbols";
  $("customHelp").textContent = chess ? "Paste a FEN string. Only its first field, the placement, is used." :
    "Enter 1 to 64 symbols, including spaces. Each Unicode code point counts separately. Case matters.";
  $("custom").value = chess ? current.match(/.{8}/g).map(s => s.replace(/\.+/g, dots => dots.length)).join("/") : current;
  $("customError").textContent = "";
  $("inputDialog").showModal();
  $("custom").select();
}

$("customForm").onsubmit = event => {
  event.preventDefault();
  let text = mode === "chess" ? $("custom").value.trim() : $("custom").value;
  if (mode === "chess") {
    const rows = text.split(/\s/)[0].split("/");
    if (rows.length !== 8 || rows.some(s => !/^[1-8prnbqkPRNBQK]+$/.test(s) || /\d\d/.test(s))) {
      $("customError").textContent = "Use eight ranks of FEN pieces and digits from 1 to 8.";
      return;
    }
    const expanded = rows.map(s => s.replace(/\d/g, n => ".".repeat(Number(n))));
    if (expanded.some(row => row.length !== 8)) {
      $("customError").textContent = "Every rank must have eight squares.";
      return;
    }
    text = expanded.join("");
  } else if (!text || [...text].length > 64) {
    $("customError").textContent = "Use 1 to 64 symbols.";
    return;
  }
  prepare(text, "custom");
  $("inputDialog").close();
};

for (const button of document.querySelectorAll("nav button")) button.onclick = () => chooseMode(button.dataset.mode);
for (const button of document.querySelectorAll(".dismiss")) button.onclick = () => button.closest("dialog").close();
$("benchmark").onclick = showBenchmark;
$("runBenchmark").onclick = showBenchmark;
$("learn").onclick = () => $("about").showModal();
$("cakebreadOrder").onclick = () => { selectOrder(false); setBoard(current); };
$("dictionaryOrder").onclick = () => { selectOrder(true); setBoard(current); };
$("step").onclick = step;
$("auto").onclick = () => {
  if (timer) return stopPlayback();
  timer = setInterval(step, 510);
  step();
};
$("restart").onclick = () => { stopPlayback(); setBoard(config.initial); };
$("random").onclick = () => {
  stopPlayback();
  const letters = [...current];
  do {
    for (let i = letters.length - 1; i > 0; i--) {
      const j = Math.floor(Math.random() * (i + 1));
      [letters[i], letters[j]] = [letters[j], letters[i]];
    }
  } while (letters.join("") === current);
  setBoard(letters.join(""));
};
$("rank").oninput = () => {
  const raw = $("rank").value.trim();
  if (/^\d{1,96}$/.test(raw) && BigInt(raw) < space.size) return jump(BigInt(raw), true);
  stopPlayback();
  $("rank").setAttribute("aria-invalid", "true");
  $("verified").hidden = true;
  $("error").hidden = false;
  $("error").textContent = "Enter an integer from 0 to " + (space.size - 1n) + ".";
};
$("rank").onkeydown = event => {
  if (event.key === "Enter" || event.key === "Escape") {
    event.preventDefault();
    if (event.key === "Escape" || $("error").hidden) jump(id);
    $("rank").select();
  }
};
$("rank").onfocus = () => $("rank").select();
$("back").onclick = () => jump(id - 1n);
$("forward").onclick = () => jump(id + 1n);
$("first").onclick = () => jump(0n);
$("last").onclick = () => jump(space.size - 1n);
$("before").onclick = () => jump(id < 6n ? 0n : id - 6n);
$("after").onclick = () => jump(id + 6n >= space.size ? space.size - 1n : id + 6n);
$("scrub").oninput = () => jump(BigInt($("scrub").value) * (space.size - 1n) / BigInt($("scrub").max));
$("copyId").onclick = async () => {
  if (!$("error").hidden) jump(id);
  try {
    await navigator.clipboard.writeText(String(id));
  } catch {
    $("rank").select();
    if (!document.execCommand("copy")) return;
  }
  $("copyId").innerHTML = icon("check");
  setTimeout(() => $("copyId").innerHTML = icon("copy"), 1200);
};
window.addEventListener("resize", resizeID);
chooseMode("explorer");
