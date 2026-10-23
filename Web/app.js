"use strict";

const bridge = window.chrome?.webview;
const state = { config: { global: [], profiles: [] }, processes: [], sel: "global", saveTimer: 0, armedDelete: null, test: { on: false, profile: -1, rows: [] } };
const MAX_TEST_ROWS = 200;

const MOUSE_LABELS = { MButton: "Middle click", XButton1: "Mouse back", XButton2: "Mouse forward" };
const KEY_LABELS = {
  Oem1: ";", Oemplus: "=", Oemcomma: ",", OemMinus: "-", OemPeriod: ".", Oem2: "/", Oem3: "`",
  Oem4: "[", Oem5: "\\", Oem6: "]", Oem7: "'", Back: "Backspace", Escape: "Esc", Next: "PageDown",
  Capital: "CapsLock", Return: "Enter", LCtrl: "Left Ctrl", RCtrl: "Right Ctrl", LShift: "Left Shift",
  RShift: "Right Shift", LAlt: "Left Alt", RAlt: "Right Alt", LWin: "Win", RWin: "Right Win",
};

const NAMED_CODES = {
  Enter: "Enter", Escape: "Escape", Space: "Space", Tab: "Tab", Backspace: "Back", Delete: "Delete",
  Insert: "Insert", Home: "Home", End: "End", PageUp: "PageUp", PageDown: "PageDown",
  ArrowUp: "Up", ArrowDown: "Down", ArrowLeft: "Left", ArrowRight: "Right", CapsLock: "CapsLock",
  ContextMenu: "Apps", PrintScreen: "PrintScreen", ScrollLock: "Scroll", Pause: "Pause", NumLock: "NumLock",
  Semicolon: "Oem1", Equal: "Oemplus", Comma: "Oemcomma", Minus: "OemMinus", Period: "OemPeriod",
  Slash: "Oem2", Backquote: "Oem3", BracketLeft: "Oem4", Backslash: "Oem5", BracketRight: "Oem6", Quote: "Oem7",
  NumpadMultiply: "Multiply", NumpadAdd: "Add", NumpadSubtract: "Subtract", NumpadDivide: "Divide",
  NumpadDecimal: "Decimal", NumpadEnter: "Enter",
  AudioVolumeUp: "VolumeUp", AudioVolumeDown: "VolumeDown", AudioVolumeMute: "VolumeMute",
  MediaPlayPause: "MediaPlayPause", MediaTrackNext: "MediaNextTrack", MediaTrackPrevious: "MediaPreviousTrack",
  MediaStop: "MediaStop", BrowserBack: "BrowserBack", BrowserForward: "BrowserForward",
  BrowserRefresh: "BrowserRefresh", BrowserHome: "BrowserHome", BrowserSearch: "BrowserSearch",
};
const MODIFIER_CODES = {
  ControlLeft: ["LCtrl", "Ctrl"], ControlRight: ["RCtrl", "Ctrl"],
  ShiftLeft: ["LShift", "Shift"], ShiftRight: ["RShift", "Shift"],
  AltLeft: ["LAlt", "Alt"], AltRight: ["RAlt", "Alt"],
  MetaLeft: ["LWin", "Win"], MetaRight: ["RWin", "Win"],
};

function keyName(code) {
  if (NAMED_CODES[code]) return NAMED_CODES[code];
  let m;
  if ((m = /^Key([A-Z])$/.exec(code))) return m[1];
  if ((m = /^Digit(\d)$/.exec(code))) return m[1];
  if ((m = /^Numpad(\d)$/.exec(code))) return "NumPad" + m[1];
  if (/^F\d{1,2}$/.test(code)) return code;
  return null;
}

/* ---------- Host bridge ---------- */

const SAMPLE = {
  global: [{ from: "CapsLock", to: "Escape" }],
  profiles: [
    { name: "Browser", exe: ["chrome.exe", "msedge.exe"], map: [{ from: "XButton1", to: "Ctrl+Shift+Tab" }, { from: "XButton2", to: "Ctrl+Tab" }, { from: "MButton", to: "Ctrl+W" }] },
    { name: "Visual Studio Code", exe: ["code.exe"], map: [{ from: "XButton1", to: "Alt+Left" }, { from: "XButton2", to: "Alt+Right" }] },
    { name: "Spotify", exe: [], map: [] },
  ],
};

function send(message) {
  if (bridge) bridge.postMessage(message);
}

if (bridge) {
  bridge.addEventListener("message", (e) => {
    if (e.data.type === "config") {
      state.config = e.data.config;
      state.processes = e.data.processes;
      render();
    } else if (e.data.type === "processes") {
      state.processes = e.data.processes;
      render();
    } else if (e.data.type === "exeSelected") {
      if (e.data.exe) addExe(currentProfile(), e.data.exe);
    } else if (e.data.type === "trace") {
      state.test.rows.push(...e.data.events);
      if (state.test.rows.length > MAX_TEST_ROWS) state.test.rows.splice(0, state.test.rows.length - MAX_TEST_ROWS);
      renderLog();
    } else if (e.data.type === "error") {
      alert(`${e.data.message}\n\nTry the action again.`);
    }
  });
}

function start() {
  if (bridge) {
    send({ type: "load" });
  } else {
    // Opened in a plain browser (design preview): use sample data.
    state.config = structuredClone(SAMPLE);
    state.processes = ["chrome.exe", "code.exe", "msedge.exe", "spotify.exe"].map((exe) => ({ exe, label: exe }));
    render();
  }
}

/* ---------- State helpers ---------- */

const isGlobal = () => state.sel === "global";
const currentProfile = () => (isGlobal() ? null : state.config.profiles[state.sel]);
const currentMap = () => (isGlobal() ? state.config.global : currentProfile().map);

function scheduleSave() {
  const status = document.getElementById("status");
  if (status) {
    status.textContent = "Saving…";
    status.classList.add("saving");
  }
  clearTimeout(state.saveTimer);
  state.saveTimer = setTimeout(() => {
    send({ type: "save", config: state.config });
    const s = document.getElementById("status");
    if (s) {
      s.textContent = "All changes saved";
      s.classList.remove("saving");
    }
  }, 400);
}

/* ---------- DOM helpers ---------- */

function el(tag, props = {}, ...children) {
  const node = document.createElement(tag);
  for (const [k, v] of Object.entries(props)) {
    if (k === "class") node.className = v;
    else if (k.startsWith("on")) node.addEventListener(k.slice(2), v);
    else if (k === "html") node.innerHTML = v;
    else node.setAttribute(k, v);
  }
  for (const c of children.flat()) if (c != null) node.append(c);
  return node;
}

const ICONS = {
  globe: '<svg viewBox="0 0 16 16"><circle cx="8" cy="8" r="6"/><path d="M2 8h12M8 2c2 2 2 10 0 12M8 2c-2 2-2 10 0 12"/></svg>',
  app: '<svg viewBox="0 0 16 16"><rect x="2" y="3" width="12" height="10" rx="2"/><path d="M2 6.5h12"/></svg>',
  x: '<svg viewBox="0 0 16 16"><path d="M4 4l8 8M12 4l-8 8"/></svg>',
  trash: '<svg viewBox="0 0 16 16"><path d="M3 4.5h10M6.5 4.5V3h3v1.5M5 4.5l.5 8h5l.5-8"/></svg>',
  arrow: '<svg viewBox="0 0 16 16"><path d="M3 8h10M9 4l4 4-4 4"/></svg>',
  plus: '<svg viewBox="0 0 16 16"><path d="M8 3v10M3 8h10"/></svg>',
};

function keycaps(token) {
  if (!token) return [el("span", { class: "placeholder" }, "Click to set")];
  if (MOUSE_LABELS[token]) return [el("span", { class: "key mouse" }, MOUSE_LABELS[token])];
  const out = [];
  token.split("+").forEach((part, i) => {
    if (i) out.push(el("span", { class: "plus" }, "+"));
    out.push(el("span", { class: "key" }, KEY_LABELS[part] ?? part));
  });
  return out;
}

/* ---------- Key capture ---------- */

function startCapture(button, kind, onDone, onCancel) {
  button.className = "capture capturing";
  button.replaceChildren(el("span", {}, kind === "trigger" ? "Press a key or mouse button…" : "Press a key or combo…"));

  let pendingModifier = null;
  const stop = () => {
    removeEventListener("keydown", onKeyDown, true);
    removeEventListener("keyup", onKeyUp, true);
    removeEventListener("mousedown", onMouseDown, true);
    removeEventListener("blur", cancel);
  };
  const done = (value) => { stop(); onDone(value); };
  const cancel = () => { stop(); onCancel(); };

  function onKeyDown(e) {
    e.preventDefault();
    e.stopPropagation();
    if (e.repeat) return;

    const modifier = MODIFIER_CODES[e.code];
    if (modifier) {
      if (kind === "trigger") return done(modifier[0]);
      pendingModifier = modifier[1];
      return;
    }
    const name = keyName(e.code);
    if (!name) return;
    if (kind === "trigger") return done(name);

    const mods = [];
    if (e.ctrlKey) mods.push("Ctrl");
    if (e.shiftKey) mods.push("Shift");
    if (e.altKey) mods.push("Alt");
    if (e.metaKey) mods.push("Win");
    done([...mods, name].join("+"));
  }

  function onKeyUp(e) {
    e.preventDefault();
    // A modifier pressed and released alone is the output itself.
    if (kind === "output" && pendingModifier && MODIFIER_CODES[e.code]) done(pendingModifier);
  }

  function onMouseDown(e) {
    if (e.button === 0) return cancel();
    e.preventDefault();
    if (kind !== "trigger") return;
    const token = { 1: "MButton", 3: "XButton1", 4: "XButton2" }[e.button];
    if (token) done(token);
  }

  addEventListener("keydown", onKeyDown, true);
  addEventListener("keyup", onKeyUp, true);
  addEventListener("mousedown", onMouseDown, true);
  addEventListener("blur", cancel);
}

/* ---------- Rendering ---------- */

function render() {
  if (state.sel !== "global" && !state.config.profiles[state.sel]) state.sel = "global";
  if (state.test.on && testProfile() !== state.test.profile) setTest(true);
  renderSidebar();
  renderMain();
}

function renderSidebar() {
  const nav = document.getElementById("profiles");
  const item = (key, icon, name, sub, count) =>
    el("button", { class: "profile" + (state.sel === key ? " active" : ""), onclick: () => { state.sel = key; render(); } },
      el("span", { class: "ico", html: icon }),
      el("span", { class: "meta" }, el("div", { class: "name" }, name), el("div", { class: "sub" }, sub)),
      el("span", { class: "count" }, String(count)));

  nav.replaceChildren(
    item("global", ICONS.globe, "Global", "Every app", state.config.global.length),
    ...state.config.profiles.map((p, i) =>
      item(i, ICONS.app, p.name || "Untitled", p.exe.join(", ") || "No apps assigned", p.map.length)));
}

function renderMain() {
  const main = document.getElementById("main");
  const profile = currentProfile();
  const map = currentMap();

  const header = el("div", { class: "header" },
    profile
      ? el("input", {
          class: "title-input", value: profile.name, "aria-label": "Profile name", spellcheck: "false",
          oninput: (e) => { profile.name = e.target.value; renderSidebar(); scheduleSave(); },
        })
      : el("div", { class: "title-static" }, "Global"),
    el("span", { id: "status", class: "status" }, "All changes saved"),
    profile ? deleteButton() : null);

  const subtitle = el("p", { class: "subtitle" },
    profile
      ? "These remaps apply only while one of the assigned apps is in focus, and override Global."
      : "These remaps apply in every app unless a profile overrides them.");

  main.replaceChildren(header, subtitle, profile ? appsCard(profile) : null, remapsCard(map), testCard());
}

/* ---------- Live tester ---------- */

const testProfile = () => (isGlobal() ? -1 : state.sel);

function setTest(on) {
  state.test.on = on;
  state.test.profile = testProfile();
  send({ type: "testMode", on, profile: state.test.profile });
}

function testCard() {
  const on = state.test.on;
  const profile = currentProfile();
  const toggle = el("button", {
    class: "btn " + (on ? "danger" : "primary"),
    onclick: () => { setTest(!on); renderMain(); },
  }, on ? "Stop testing" : "Start testing");
  const clear = el("button", { class: "btn ghost", onclick: () => { state.test.rows = []; renderLog(); } }, "Clear");

  return el("section", { class: "card" },
    el("div", { class: "card-head" },
      el("div", { class: "card-title" }, "Test"),
      el("div", { class: "card-hint" }, on ? "Logging while this window is focused" : "Off. Nothing is logged")),
    el("p", { class: "test-note" },
      on
        ? `Logging is on. Remaps for ${profile ? `"${profile.name || "Untitled"}"` : "Global"} are live in this window, and every key and mouse event is shown below. The log is never saved. Capturing keys in Remaps is affected while testing.`
        : "Start testing to see each key and mouse event, which remap matched, and what was sent. Typed keys are shown, so the log is kept in memory only and cleared when this window closes."),
    el("div", { class: "test-actions" }, toggle, clear),
    el("div", { id: "test-log", class: "test-log", role: "log", "aria-label": "Input event log" }));
}

function renderLog() {
  const log = document.getElementById("test-log");
  if (!log) return;
  const rows = state.test.rows;
  const stick = log.scrollTop + log.clientHeight >= log.scrollHeight - 8;
  log.replaceChildren(...(rows.length
    ? rows.map((r) => el("div", { class: `trace ${r.result} ${r.kind}` },
        el("span", { class: "t-time" }, r.time),
        el("span", { class: "t-kind" }, r.kind === "injected" ? "sent" : r.kind),
        el("span", { class: "t-key" }, (r.mods ? r.mods + "+" : "") + r.key),
        el("span", { class: "t-dir" }, r.down ? "down" : "up"),
        el("span", { class: "t-result" }, r.result),
        el("span", { class: "t-out" }, r.output ? (r.result === "remapped" ? "-> " : "") + r.output : "")))
    : [el("div", { class: "empty" }, state.test.on ? "Press a key or mouse button." : "No events.")]));
  if (stick) log.scrollTop = log.scrollHeight;
}

function deleteButton() {
  const armed = state.armedDelete === state.sel;
  const btn = el("button", {
    class: "btn danger" + (armed ? " armed" : ""),
    onclick: () => {
      if (!armed) {
        state.armedDelete = state.sel;
        setTimeout(() => { state.armedDelete = null; if (isConnected(btn)) renderMain(); }, 3000);
        return renderMain();
      }
      state.config.profiles.splice(state.sel, 1);
      state.sel = "global";
      state.armedDelete = null;
      scheduleSave();
      render();
    },
  }, el("span", { html: ICONS.trash }), armed ? "Click again to delete" : "Delete");
  return btn;
}

const isConnected = (node) => document.body.contains(node);

function appsCard(profile) {
  const list = el("datalist", { id: "running" }, ...state.processes.map((p) => {
    const process = typeof p === "string" ? { exe: p, label: p } : p;
    return el("option", { value: process.exe, label: process.label });
  }));
  const input = el("input", {
    class: "text-input", list: "running", placeholder: "Add app, e.g. chrome.exe", spellcheck: "false", "aria-label": "Add app executable",
  });
  const add = () => addExe(profile, input.value);
  input.addEventListener("keydown", (e) => { if (e.key === "Enter") add(); });
  input.addEventListener("change", add);

  const chips = profile.exe.map((exe, i) =>
    el("span", { class: "chip" }, exe,
    el("button", { "aria-label": `Remove ${exe}`, html: ICONS.x, onclick: () => { profile.exe.splice(i, 1); scheduleSave(); render(); } })));
  const sorted = state.processes
    .map((p) => (typeof p === "string" ? { exe: p, display: p, label: p } : p))
    .sort((a, b) => a.exe.localeCompare(b.exe, undefined, { sensitivity: "base" }));
  const processSelect = el("select", { class: "process-select", "aria-label": "Running process" },
    el("option", { value: "" }, sorted.length ? "Choose a running app…" : "No visible apps found"),
    ...sorted.map((p) => {
      const name = p.display ?? p.exe;
      return el("option", { value: p.exe }, p.label && p.label !== name ? `${name} (${p.label})` : name);
    }));
  const addProcess = () => {
    if (processSelect.value) addExe(profile, processSelect.value);
  };

  return el("section", { class: "card" },
    el("div", { class: "card-head" },
    el("div", { class: "card-title" }, "Applies to"),
    el("div", { class: "card-hint" }, "Matched by executable name")),
    el("div", { class: "chips" }, ...chips, input, list,
    el("button", { class: "btn", onclick: () => send({ type: "browseExe" }) }, "Browse"),
    processSelect,
    el("button", { class: "btn", onclick: addProcess }, "Add"),
    el("button", { class: "btn ghost", onclick: () => send({ type: "listProcesses" }) }, "Refresh")));
}

function addExe(profile, value) {
  if (!profile || typeof value !== "string") return;
  let exe = value.trim().toLowerCase();
  if (!exe) return;
  if (!exe.includes(".")) exe += ".exe";
  if (!profile.exe.some((item) => item.toLowerCase() === exe)) profile.exe.push(exe);
  scheduleSave();
  render();
  document.querySelector(".text-input")?.focus();
}

function remapsCard(map) {
  const counts = {};
  map.forEach((m) => { if (m.from) counts[m.from] = (counts[m.from] ?? 0) + 1; });

  const rows = map.map((m, i) => {
    const trigger = captureButton(m.from, counts[m.from] > 1, "trigger", (v) => { m.from = v; }, i);
    const output = captureButton(m.to, false, "output", (v) => { m.to = v; }, i);
    return el("div", { class: "row" },
      trigger, el("span", { class: "arrow", html: ICONS.arrow }), output,
      el("button", { class: "icon-btn", "aria-label": "Delete remap", html: ICONS.trash, onclick: () => { map.splice(i, 1); scheduleSave(); render(); } }));
  });

  return el("section", { class: "card" },
    el("div", { class: "card-head" },
      el("div", { class: "card-title" }, "Remaps"),
      el("div", { class: "card-hint" }, "Click a box, then press the input")),
    map.length
      ? el("div", {}, el("div", { class: "row-head" }, el("span", {}, "When I press"), el("span"), el("span", {}, "Send"), el("span")), el("div", { class: "rows" }, ...rows))
      : el("div", { class: "empty" }, "No remaps yet."),
    el("button", { class: "btn primary add-row", onclick: () => addMapping(map) }, el("span", { html: ICONS.plus }), "Add remap"));
}

function captureButton(value, duplicate, kind, assign, index) {
  const btn = el("button", { class: "capture" + (duplicate ? " dup" : ""), title: duplicate ? "Another remap uses this trigger" : "", "data-kind": kind, "data-index": String(index) }, ...keycaps(value));
  btn.addEventListener("click", () => {
    if (btn.classList.contains("capturing")) return;
    startCapture(btn, kind,
      (v) => {
        assign(v);
        scheduleSave();
        render();
        // After a new trigger, jump straight to its output.
        if (kind === "trigger") document.querySelector(`.capture[data-kind="output"][data-index="${index}"]`)?.click();
      },
      () => {
        const map = currentMap();
        const row = map[index];
        if (row && !row.from && !row.to) map.splice(index, 1);
        render();
      });
  });
  return btn;
}

function addMapping(map) {
  map.push({ from: "", to: "" });
  render();
  document.querySelector(`.capture[data-kind="trigger"][data-index="${map.length - 1}"]`)?.click();
  document.querySelector(".main").scrollTop = 1e6;
}

document.getElementById("add-profile").addEventListener("click", () => {
  state.config.profiles.push({ name: "New profile", exe: [], map: [] });
  state.sel = state.config.profiles.length - 1;
  scheduleSave();
  render();
  const input = document.querySelector(".title-input");
  input?.focus();
  input?.select();
});

start();
