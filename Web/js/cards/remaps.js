import { scheduleSave } from "../bridge.js";
import { startCapture } from "../capture.js";
import { ICONS, el } from "../dom.js";
import { KEY_LABELS, MOUSE_LABELS } from "../keys.js";
import { render } from "../render.js";
import { currentMap } from "../state.js";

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

export function remapsCard(map) {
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
