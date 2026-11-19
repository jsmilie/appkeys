import { send } from "../bridge.js";
import { el } from "../dom.js";

const MAX_LINES = 2000;
const probe = { on: false, lines: [] };

function paint() {
  const log = document.getElementById("probe-log");
  if (log) {
    log.replaceChildren(...probe.lines.map((line) => el("div", { class: "probe-line" }, line)));
    log.scrollTop = log.scrollHeight;
  }
  const toggle = document.getElementById("probe-toggle");
  if (toggle) toggle.textContent = probe.on ? "Stop" : "Start";
}

export function receiveProbe(msg) {
  if (msg.type === "probeState") probe.on = msg.on;
  else {
    probe.lines.push(msg.line);
    if (probe.lines.length > MAX_LINES) probe.lines.splice(0, probe.lines.length - MAX_LINES);
  }
  paint();
}

/** Leaving Settings stops the probe so nothing keeps listening in the background. */
export function stopProbe() {
  if (probe.on) send({ type: "probe", on: false });
}

function copyLog(button) {
  navigator.clipboard.writeText(probe.lines.join("\n")).then(() => {
    button.textContent = "Copied";
    setTimeout(() => { button.textContent = "Copy log"; }, 1500);
  });
}

/** Settings card that lists Logitech devices and logs their raw input and HID++ controls. Read-only. */
export function probeCard() {
  const copy = el("button", { class: "btn", onclick: () => copyLog(copy) }, "Copy log");
  const card = el("section", { class: "card" },
    el("div", { class: "card-head" }, el("div", { class: "card-title" }, "Logitech probe")),
    el("p", { class: "test-note" }, "Finds out which Logitech buttons Windows can see. Lists devices, logs raw input while running and reads each device's button table over HID++. It never changes a device. Close Options+ or G HUB to see which one owns a button."),
    el("div", { class: "test-actions" },
      el("button", { class: "btn", id: "probe-toggle", onclick: () => send({ type: "probe", on: !probe.on }) }, probe.on ? "Stop" : "Start"),
      el("button", { class: "btn", onclick: () => { probe.lines = []; paint(); } }, "Clear"),
      copy),
    el("div", { id: "probe-log", class: "test-log", role: "log", "aria-label": "Logitech probe log" }));
  queueMicrotask(paint);
  return card;
}
