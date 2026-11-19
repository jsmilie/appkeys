export const PAGE = `<!doctype html>
<html lang="en">
<head>
<meta charset="utf-8">
<title>AppKeys feature board</title>
<meta name="viewport" content="width=device-width, initial-scale=1">
<style>
  :root { color-scheme: dark; --bg:#1e2227; --card:#2a3038; --fg:#e6e9ee; --muted:#9aa4b2; --accent:#4c9aff; --line:#444c56; }
  body { margin:0; font:14px system-ui, sans-serif; background:var(--bg); color:var(--fg); }
  header { padding:12px 16px; display:flex; gap:8px; align-items:center; flex-wrap:wrap; }
  .top { position:sticky; top:0; z-index:10; background:var(--bg); border-bottom:1px solid var(--line); }
  h1 { font-size:16px; margin:0 12px 0 0; }
  input, select, textarea, button { font:inherit; color:var(--fg); background:var(--card); border:1px solid var(--line); border-radius:4px; padding:5px 8px; }
  button { cursor:pointer; }
  :focus-visible { outline:2px solid var(--accent); outline-offset:1px; }
  .sr { position:absolute; left:-9999px; }
  #title { flex:1; min-width:200px; }
  main { display:grid; grid-template-columns:repeat(4, minmax(220px, 1fr)); gap:12px; padding:12px 16px 16px; align-items:stretch; }
  section { background:#242a31; border-radius:6px; padding:8px; min-height:calc(100vh - 150px); }
  .head { display:flex; align-items:center; gap:6px; margin:4px 4px 8px; }
  .head h2 { flex:1; margin:0; }
  .head button { padding:2px 8px; font-size:12px; }
  .head .fold { border:0; background:none; color:var(--muted); padding:2px 4px; }
  section.collapsed > :not(.head) { display:none; }
  section h2 { font-size:13px; margin:4px 4px 8px; text-transform:uppercase; letter-spacing:.04em; color:var(--muted); }
  .hint { color:var(--muted); font-size:12px; margin:0 4px 8px; }
  article { background:var(--card); border-radius:4px; padding:8px; margin-bottom:8px; }
  summary { cursor:grab; font-weight:600; }
  section.over { outline:2px dashed var(--accent); }
  .meta { color:var(--muted); font-size:12px; font-weight:400; margin-top:2px; }
  label.f { display:block; margin-top:8px; color:var(--muted); font-size:12px; }
  textarea, article input.wide { width:100%; box-sizing:border-box; margin-top:2px; }
  textarea { min-height:52px; resize:vertical; }
  .items .row { display:flex; gap:4px; margin-top:4px; align-items:center; }
  .items .row input[type=text] { flex:1; min-width:0; }
  .row.done input[type=text] { text-decoration:line-through; color:var(--muted); }
  .actions { display:flex; gap:6px; margin-top:10px; }
  .actions select { flex:1; }
  #status { padding:0 16px 12px; color:var(--muted); min-height:1em; }
  #status.error { color:#ff7b72; }
</style>
</head>
<body>
<div class="top">
<header>
  <h1>AppKeys feature board</h1>
  <label for="title" class="sr">New idea</label>
  <input id="title" placeholder="New idea (added to Backlog)" maxlength="200">
  <button id="add">Add</button>
  <button id="build">Build</button>
  <button id="run">Run app</button>
  <label for="version" class="sr">Installer version</label>
  <input id="version" size="8" placeholder="1.2.3" maxlength="20" list="versions" pattern="\\d+\\.\\d+\\.\\d+">
  <datalist id="versions"></datalist>
  <button id="installer">Build installer</button>
</header>
<div id="status" role="status" aria-live="polite"></div>
</div>
<main id="board"></main>
<script>
const STATUSES = ["backlog", "in-progress", "review", "complete"];
const LABELS = { "backlog": "Backlog", "in-progress": "In progress", "review": "Review", "complete": "Complete" };
const HINTS = {
  "backlog": "Spec out ideas here with the agent. Ask the agent to build a card, or drag it to In progress.",
  "in-progress": "Being built. The agent moves cards here when it starts and ticks plan steps as it goes.",
  "review": "Built by the agent. Check it, then move to Complete or back.",
  "complete": ""
};
const $ = (id) => document.getElementById(id);
const statusEl = $("status");
const openCards = new Set();
const COLLAPSIBLE = ["review", "complete"];
const folded = new Set(JSON.parse(localStorage.getItem("folded") || "[]"));
let editing = false;

function say(msg, err) { statusEl.textContent = msg; statusEl.className = err ? "error" : ""; }

async function call(method, url, body) {
  const r = await fetch(url, { method, headers: { "content-type": "application/json" }, body: body ? JSON.stringify(body) : undefined });
  const j = await r.json();
  if (!r.ok) throw new Error(j.error || r.statusText);
  return j;
}

function h(tag, props, children) {
  const e = document.createElement(tag);
  Object.assign(e, props || {});
  for (const c of children || []) e.append(c);
  return e;
}

function render(features) {
  const board = $("board");
  board.replaceChildren();
  for (const s of STATUSES) {
    const items = features.filter((f) => f.status === s);
    const sec = h("section", {}, []);
    const head = h("div", { className: "head" }, [h("h2", { textContent: LABELS[s] + " (" + items.length + ")" })]);
    if (COLLAPSIBLE.includes(s)) {
      const fold = h("button", { className: "fold" });
      const paint = () => {
        const on = folded.has(s);
        sec.classList.toggle("collapsed", on);
        fold.textContent = on ? "Expand" : "Collapse";
        fold.setAttribute("aria-expanded", String(!on));
        fold.setAttribute("aria-label", (on ? "Expand " : "Collapse ") + LABELS[s]);
      };
      fold.addEventListener("click", () => {
        if (folded.has(s)) folded.delete(s); else folded.add(s);
        localStorage.setItem("folded", JSON.stringify([...folded]));
        paint();
      });
      paint();
      head.prepend(fold);
    }
    if (s === "review" && items.length) {
      const all = h("button", { textContent: "Move all" });
      all.setAttribute("aria-label", "Move all Review cards to Complete");
      all.addEventListener("click", async () => {
        if (!confirm("Move all " + items.length + " Review cards to Complete?")) return;
        try { for (const f of items) await call("PUT", "/api/features/" + f.id, { status: "complete" }); say("Moved " + items.length + " cards to Complete"); }
        catch (e) { say(e.message, true); }
        load();
      });
      head.append(all);
    }
    sec.append(head);
    sec.setAttribute("aria-label", LABELS[s]);
    sec.addEventListener("dragover", (e) => { e.preventDefault(); sec.classList.add("over"); });
    sec.addEventListener("dragleave", () => sec.classList.remove("over"));
    sec.addEventListener("drop", (e) => {
      e.preventDefault();
      sec.classList.remove("over");
      const f = features.find((x) => x.id === e.dataTransfer.getData("text/plain"));
      if (f && f.status !== s) save(f, { status: s }).then(load);
    });
    if (HINTS[s]) sec.append(h("p", { className: "hint", textContent: HINTS[s] }));
    for (const f of items) sec.append(card(f));
    board.append(sec);
  }
}

function textField(f, key, label, multiline) {
  const input = h(multiline ? "textarea" : "input", { value: f[key] || "" });
  if (!multiline) { input.type = "text"; input.className = "wide"; }
  input.addEventListener("change", () => save(f, { [key]: input.value }));
  return h("label", { className: "f", textContent: label }, [input]);
}

function listField(f, key, label) {
  const wrap = h("div", { className: "items" });
  const current = () => f[key].map((x) => Object.assign({}, x));
  const push = (items) => { f[key] = items; save(f, { [key]: items }); };
  const draw = () => {
    wrap.replaceChildren();
    f[key].forEach((it, i) => {
      const row = h("div", { className: "row" + (it.done ? " done" : "") });
      const cb = h("input", { type: "checkbox", checked: !!it.done });
      cb.setAttribute("aria-label", "Done: " + it.text);
      cb.addEventListener("change", () => { const n = current(); n[i].done = cb.checked; push(n); draw(); });
      const t = h("input", { type: "text", value: it.text });
      t.setAttribute("aria-label", label + " item");
      t.addEventListener("change", () => { const n = current(); if (t.value.trim()) n[i].text = t.value; else n.splice(i, 1); push(n); draw(); });
      const del = h("button", { textContent: "x" });
      del.setAttribute("aria-label", "Remove item");
      del.addEventListener("click", () => { const n = current(); n.splice(i, 1); push(n); draw(); });
      row.append(cb, t, del);
      wrap.append(row);
    });
    const add = h("input", { type: "text", placeholder: "Add step, press Enter" });
    add.setAttribute("aria-label", "Add to " + label);
    add.addEventListener("keydown", (e) => {
      if (e.key !== "Enter" || !add.value.trim()) return;
      const n = current();
      n.push({ text: add.value, done: false });
      push(n); draw();
    });
    wrap.append(h("div", { className: "row" }, [add]));
  };
  draw();
  return h("div", { className: "f" }, [h("div", { className: "f", textContent: label }), wrap]);
}

function save(f, patch) {
  return call("PUT", "/api/features/" + f.id, patch).then(() => say("Saved")).catch((e) => say(e.message, true));
}

function card(f) {
  const done = f.plan.filter((p) => p.done).length;
  const bits = [];
  if (f.plan.length) bits.push("plan " + done + "/" + f.plan.length);
  if (f.branch) bits.push(f.branch);
  const sum = h("summary", { textContent: f.title }, [h("div", { className: "meta", textContent: bits.join(" | ") })]);
  const d = h("details", {}, [sum]);
  d.open = openCards.has(f.id);
  d.addEventListener("toggle", () => { if (d.open) openCards.add(f.id); else openCards.delete(f.id); });

  d.append(
    textField(f, "title", "Title", false),
    textField(f, "spec", "Spec", true),
    listField(f, "plan", "Plan steps"),
    textField(f, "branch", "Branch", false)
  );

  const sel = h("select");
  sel.setAttribute("aria-label", "Move " + f.title + " to");
  for (const s of STATUSES) sel.append(h("option", { value: s, textContent: LABELS[s], selected: s === f.status }));
  sel.addEventListener("change", () => save(f, { status: sel.value }).then(load));
  const del = h("button", { textContent: "Delete" });
  del.setAttribute("aria-label", "Delete " + f.title);
  del.addEventListener("click", () => { if (confirm("Delete this card?")) call("DELETE", "/api/features/" + f.id).then(load).catch((e) => say(e.message, true)); });
  const acts = [];
  const ask = (kind, label, msg) => {
    const b = h("button", { textContent: label });
    b.setAttribute("aria-label", label + ": " + f.title);
    b.addEventListener("click", () => call("POST", "/api/features/" + f.id + "/" + kind).then(() => say(msg)).catch((e) => say(e.message, true)));
    return b;
  };
  if (f.status === "backlog") acts.push(ask("refine", "Refine feature", "Sent refine request to the agent"));
  if (f.status === "backlog" || f.status === "in-progress") acts.push(ask("build", "Build feature", "Sent build request to the agent"));
  if (acts.length) d.append(h("div", { className: "actions" }, acts));
  d.append(h("div", { className: "actions" }, [sel, del]));

  const a = h("article", {}, [d]);
  sum.draggable = true;
  sum.addEventListener("dragstart", (e) => { e.dataTransfer.setData("text/plain", f.id); e.dataTransfer.effectAllowed = "move"; });
  a.addEventListener("focusin", () => { editing = true; });
  a.addEventListener("focusout", () => { editing = false; });
  return a;
}

async function load() {
  try { render((await call("GET", "/api/board")).features); }
  catch (e) { say(e.message, true); }
}

$("add").addEventListener("click", async () => {
  const title = $("title").value.trim();
  if (!title) return say("Enter a title", true);
  try { await call("POST", "/api/features", { title }); $("title").value = ""; load(); }
  catch (e) { say(e.message, true); }
});
$("title").addEventListener("keydown", (e) => { if (e.key === "Enter") $("add").click(); });

for (const [id, label, busy] of [["build", "Build", "Building..."], ["run", "Run app", "Starting..."]]) {
  $(id).addEventListener("click", async () => {
    const btn = $(id);
    btn.disabled = true;
    btn.textContent = busy;
    say(busy);
    try { const r = await call("POST", "/api/" + id); say(r.message, !r.ok); }
    catch (e) { say(e.message, true); }
    btn.disabled = false;
    btn.textContent = label;
  });
}

$("installer").addEventListener("click", async () => {
  const btn = $("installer");
  const version = $("version").value.trim();
  if (!/^\\d+\\.\\d+\\.\\d+$/.test(version)) return say("Version must look like 1.2.3", true);
  btn.disabled = true;
  btn.textContent = "Building...";
  say("Building installers, this takes a minute or two...");
  try { const r = await call("POST", "/api/installer", { version }); say(r.message, !r.ok); localStorage.setItem("installerVersion", version); loadVersions(); }
  catch (e) { say(e.message, true); }
  btn.disabled = false;
  btn.textContent = "Build installer";
});
function loadVersions() {
  return call("GET", "/api/version").then((r) => {
    $("versions").replaceChildren(...r.built.map((v) => h("option", { value: v })));
    $("version").value = $("version").value || localStorage.getItem("installerVersion") || r.version;
  }).catch(() => {});
}
$("version").addEventListener("change", () => localStorage.setItem("installerVersion", $("version").value.trim()));
loadVersions();

const es = new EventSource("/events");
es.onmessage = () => { if (!editing) load(); };
load();
</script>
</body>
</html>`;
