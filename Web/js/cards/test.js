import { send } from "../bridge.js";
import { el } from "../dom.js";
import { state, testPayload } from "../state.js";

export function setTest(on) {
  state.test.on = on;
  if (on) {
    state.foreground = null;
    const banner = document.getElementById("foreground-status");
    if (banner) {
      banner.hidden = true;
      banner.replaceChildren();
    }
  }
  send({ type: "testMode", on, ...testPayload() });
}

function targetSelect(rerender) {
  const profiles = state.config.profiles.map((p, i) =>
    el("option", { value: `p:${i}` }, p.name || "Untitled"));
  const apps = state.processes
    .map((p) => (typeof p === "string" ? { exe: p, display: p, label: p } : p))
    .sort((a, b) => a.exe.localeCompare(b.exe, undefined, { sensitivity: "base" }))
    .map((p) => {
      const name = p.display ?? p.exe;
      return el("option", { value: `x:${p.exe}` }, p.label && p.label !== name ? `${name} (${p.label})` : name);
    });
  const select = el("select", { class: "process-select", "aria-label": "Simulated app" },
    el("option", { value: "global" }, "Global only (no app)"),
    profiles.length ? el("optgroup", { label: "Profiles" }, ...profiles) : null,
    apps.length ? el("optgroup", { label: "Running apps" }, ...apps) : null);
  select.value = state.test.target;
  if (select.value !== state.test.target) { state.test.target = "global"; select.value = "global"; }
  select.addEventListener("change", () => {
    state.test.target = select.value;
    if (state.test.on) setTest(true);
    rerender();
  });
  return select;
}

export function testCard(rerender) {
  const on = state.test.on;
  const toggle = el("button", {
    class: "btn " + (on ? "danger" : "primary"),
    onclick: () => { setTest(!on); rerender(); },
  }, on ? "Stop testing" : "Start testing");
  const clear = el("button", { class: "btn ghost", onclick: () => { state.test.rows = []; renderLog(); } }, "Clear");
  const refresh = el("button", { class: "btn ghost", onclick: () => send({ type: "listProcesses" }) }, "Refresh apps");

  return el("section", { class: "card" },
    el("div", { class: "card-head" },
      el("div", { class: "card-title" }, "Test"),
      el("div", { class: "card-hint" }, on ? "Logging while this window is focused" : "Off. Nothing is logged")),
    el("p", { class: "test-note" },
      on
        ? "Logging is on. Remaps for the simulated app are live in this window, and every key and mouse event is shown below. The log is never saved. Testing stops when you leave this tab."
        : "Pick the app to simulate, then start testing to see each key and mouse event, which remap matched, and what was sent. Typed keys are shown, so the log is kept in memory only and cleared when this window closes."),
    el("div", { class: "test-actions" }, targetSelect(rerender), refresh),
    el("div", { class: "test-actions" }, toggle, clear),
    el("div", { id: "test-log", class: "test-log", role: "log", "aria-label": "Input event log" }));
}

export function renderLog() {
  const log = document.getElementById("test-log");
  if (!log) return;
  const rows = state.test.rows;
  const stick = log.scrollTop + log.clientHeight >= log.scrollHeight - 8;
  log.replaceChildren(...(rows.length
    ? rows.map((r) => el("div", { class: `trace ${r.result} ${r.kind}` },
        el("span", { class: "t-time" }, r.time),
        el("span", { class: "t-kind" }, r.kind === "injected" ? "sent" : r.kind),
        el("span", { class: "t-key" }, r.kind === "macro" ? "" : (r.mods ? r.mods + "+" : "") + r.key),
        el("span", { class: "t-dir" }, r.kind === "macro" ? "" : r.down ? "down" : "up"),
        el("span", { class: "t-result" }, r.result),
        el("span", { class: "t-out" }, r.output ? (r.result === "remapped" ? "-> " : "") + r.output : "")))
    : [el("div", { class: "empty" }, state.test.on ? "Press a key or mouse button." : "No events.")]));
  if (stick) log.scrollTop = log.scrollHeight;
}
