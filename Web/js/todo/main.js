const bridge = window.chrome?.webview;
const send = (message) => bridge?.postMessage(message);
const $ = (id) => document.getElementById(id);

const SAMPLE = [
  { text: "Send the report", done: false, created: "2026-11-17", remind: "2026-11-19T09:00" },
  { text: "Rebuild the installer", done: true, created: "2026-11-17", completed: "2026-11-18" },
];

let items = [];
let filter = "all";
let remindIndex = -1;
let dragFrom = -1;
let saveTimer = 0;

const pad = (n) => String(n).padStart(2, "0");
const localDay = (d = new Date()) => `${d.getFullYear()}-${pad(d.getMonth() + 1)}-${pad(d.getDate())}`;
const localTime = (d) => `${localDay(d)}T${pad(d.getHours())}:${pad(d.getMinutes())}`;
function nextWorkday8() {
  const d = new Date();
  do d.setDate(d.getDate() + 1); while (d.getDay() === 0 || d.getDay() === 6);
  d.setHours(8, 0, 0, 0);
  return d;
}
const shortDay = (s) => new Date(`${s}T00:00`).toLocaleDateString([], { month: "short", day: "numeric" });
const shortTime = (s) => new Date(s).toLocaleString([], { month: "short", day: "numeric", hour: "numeric", minute: "2-digit" });

function save() {
  $("todo-status").textContent = "Saving\u2026";
  clearTimeout(saveTimer);
  saveTimer = setTimeout(() => {
    send({ type: "save", items });
    $("todo-status").textContent = "Saved";
  }, 250);
}

function span(cls, text) {
  const s = document.createElement("span");
  if (cls) s.className = cls;
  s.textContent = text;
  return s;
}

function button(cls, label, svg, onclick) {
  const b = document.createElement("button");
  b.type = "button";
  b.className = cls;
  b.title = label;
  b.setAttribute("aria-label", label);
  b.innerHTML = svg;
  b.addEventListener("click", onclick);
  return b;
}

const BELL = '<svg viewBox="0 0 16 16" aria-hidden="true"><path d="M4 11V7a4 4 0 018 0v4l1 1.5H3zM6.5 14h3"/></svg>';
const TRASH = '<svg viewBox="0 0 16 16" aria-hidden="true"><path d="M3 4.5h10M6.5 4.5V3h3v1.5M5 4.5l.5 8h5l.5-8"/></svg>';

function meta(item) {
  const m = document.createElement("div");
  m.className = "todo-meta";
  if (item.created) m.append(span("", `Added ${shortDay(item.created)}`));
  if (item.done && item.completed) m.append(span("", `Done ${shortDay(item.completed)}`));
  if (item.remind) {
    const late = !item.done && !item.reminded && new Date(item.remind) < new Date();
    m.append(span(late ? "late" : item.done || item.reminded ? "" : "due", `${item.reminded ? "Reminded" : "Remind"} ${shortTime(item.remind)}`));
  }
  return m;
}

function row(item, index) {
  const li = document.createElement("li");
  li.className = "todo-item" + (item.done ? " done" : "");
  li.draggable = true;
  const check = document.createElement("input");
  check.type = "checkbox";
  check.checked = item.done;
  check.setAttribute("aria-label", `Complete: ${item.text}`);
  check.addEventListener("change", () => {
    item.done = check.checked;
    item.completed = item.done ? localDay() : null;
    update();
  });
  check.addEventListener("keydown", (e) => {
    if (!e.altKey || (e.key !== "ArrowUp" && e.key !== "ArrowDown")) return;
    e.preventDefault();
    const to = index + (e.key === "ArrowUp" ? -1 : 1);
    move(index, to);
    document.querySelectorAll(".todo-item input")[to]?.focus();
  });
  const body = document.createElement("div");
  body.className = "todo-body";
  body.append(span("todo-text", item.text), meta(item));
  const grip = span("todo-grip", "\u22EE\u22EE");
  grip.title = "Drag to reorder, or press Alt and an arrow key on the checkbox";
  const bell = button("todo-act" + (item.remind ? " on" : ""), "Remind me", BELL, () => openRemind(index, li));
  const del = button("todo-act del", "Delete", TRASH, () => { items.splice(index, 1); update(); });
  li.addEventListener("dragstart", () => { dragFrom = index; li.classList.add("dragging"); });
  li.addEventListener("dragend", () => li.classList.remove("dragging"));
  li.addEventListener("dragover", (e) => { e.preventDefault(); li.classList.add("drop-target"); });
  li.addEventListener("dragleave", () => li.classList.remove("drop-target"));
  li.addEventListener("drop", (e) => { e.preventDefault(); move(dragFrom, index); });
  li.append(grip, check, body, bell, del);
  return li;
}

function move(from, to) {
  if (from < 0 || to < 0 || from >= items.length || to >= items.length || from === to) return;
  items.splice(to, 0, ...items.splice(from, 1));
  update();
}

function render() {
  const list = $("todo-list");
  const shown = items.map((item, i) => [item, i]).filter(([item]) => filter === "all" || (filter === "done") === item.done);
  $("todo-count").textContent = `${items.filter((i) => !i.done).length} open`;
  list.replaceChildren(...shown.map(([item, i]) => row(item, i)));
  if (!shown.length) {
    const empty = document.createElement("li");
    empty.className = "todo-empty";
    empty.textContent = items.length ? "Nothing in this view." : "No todos yet.";
    list.append(empty);
  }
}

function update() {
  closeRemind();
  render();
  save();
}

function openRemind(index, li) {
  remindIndex = index;
  $("todo-when").value = items[index].remind || localTime(nextWorkday8());
  const pop = $("todo-remind");
  pop.hidden = false;
  pop.style.top = `${Math.max(0, Math.min(li.getBoundingClientRect().bottom, window.innerHeight - pop.offsetHeight - 8))}px`;
  $("todo-when").focus();
}

function closeRemind() {
  remindIndex = -1;
  $("todo-remind").hidden = true;
}

$("remind-set").addEventListener("click", () => {
  const when = $("todo-when").value;
  if (!when || remindIndex < 0) return;
  items[remindIndex].remind = when;
  items[remindIndex].reminded = false;
  update();
});
$("remind-clear").addEventListener("click", () => {
  if (remindIndex < 0) return;
  items[remindIndex].remind = null;
  items[remindIndex].reminded = false;
  update();
});
$("remind-cancel").addEventListener("click", closeRemind);
document.addEventListener("keydown", (e) => { if (e.key === "Escape") closeRemind(); });

$("todo-add").addEventListener("submit", (e) => {
  e.preventDefault();
  const text = $("todo-new").value.trim();
  if (!text) return;
  items.push({ text, done: false, created: localDay(), completed: null, remind: null, reminded: false });
  $("todo-new").value = "";
  update();
});

document.querySelector(".todo-filters").addEventListener("click", (e) => {
  const f = e.target.dataset?.filter;
  if (!f) return;
  filter = f;
  document.querySelectorAll(".todo-chip").forEach((b) => {
    b.classList.toggle("on", b.dataset.filter === f);
    b.setAttribute("aria-pressed", String(b.dataset.filter === f));
  });
  render();
});

$("todo-file").addEventListener("click", () => send({ type: "openFile" }));

function receive(list, path) {
  items = list;
  $("todo-path").textContent = path ?? "";
  $("todo-path").title = path ?? "";
  $("todo-status").textContent = "";
  closeRemind();
  render();
}

if (bridge) {
  bridge.addEventListener("message", (e) => {
    if (e.data.type === "todo") receive(e.data.items, e.data.path);
    else if (e.data.type === "error") $("todo-status").textContent = e.data.message;
  });
  send({ type: "load" });
} else {
  receive(structuredClone(SAMPLE), "%AppData%\\AppKeys\\todo.md");
}
$("todo-new").focus();
