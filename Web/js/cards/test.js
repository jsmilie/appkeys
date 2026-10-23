import { send } from "../bridge.js";
import { el } from "../dom.js";
import { renderMain } from "../render.js";
import { currentProfile, state, testProfile } from "../state.js";

export function setTest(on) {
  state.test.on = on;
  state.test.profile = testProfile();
  send({ type: "testMode", on, profile: state.test.profile });
}

export function testCard() {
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
