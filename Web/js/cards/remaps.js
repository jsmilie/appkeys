import { scheduleSave } from "../bridge.js";
import { startCapture } from "../capture.js";
import { ICONS, el } from "../dom.js";
import { canonicalTrigger } from "../keys.js";
import { render } from "../render.js";
import { currentMap } from "../state.js";
import { keycaps } from "./keycaps.js";
import { macroCell, newMacro } from "./macro.js";

export function remapsCard(map) {
  const counts = {};
  const trigger = (m) => canonicalTrigger(m.from);
  map.forEach((m) => { if (m.from) counts[trigger(m)] = (counts[trigger(m)] ?? 0) + 1; });

  const rows = map.map((m, i) => {
    const from = captureButton(m.from, counts[trigger(m)] > 1, (v) => { m.from = v; }, i);
    return el("div", { class: "row" },
      from, el("span", { class: "arrow", html: ICONS.arrow }), macroCell(m, i),
      el("button", { class: "icon-btn", "aria-label": "Delete remap", html: ICONS.trash, onclick: () => { map.splice(i, 1); scheduleSave(); render(); } }));
  });

  return el("section", { class: "card" },
    el("div", { class: "card-head" },
      el("div", { class: "card-title" }, "Remaps"),
      el("div", { class: "card-hint" }, "Click a box, then press the input")),
    map.length
      ? el("div", {}, el("div", { class: "row-head" }, el("span", {}, "When I press"), el("span"), el("span", {}, "Do"), el("span")), el("div", { class: "rows" }, ...rows))
      : el("div", { class: "empty" }, "No remaps yet."),
    el("button", { class: "btn primary add-row", onclick: () => addMapping(map) }, el("span", { html: ICONS.plus }), "Add remap"));
}

function captureButton(value, duplicate, assign, index) {
  const btn = el("button", { class: "capture" + (duplicate ? " dup" : ""), title: duplicate ? "Another remap uses this trigger" : "", "data-kind": "trigger", "data-index": String(index) }, ...keycaps(value));
  btn.addEventListener("click", () => {
    if (btn.classList.contains("capturing")) return;
    startCapture(btn, "trigger",
      (v) => {
        assign(v);
        scheduleSave();
        render();
        // After a new trigger, jump straight to the first block when it is still empty.
        const first = document.querySelector(`.macro[data-index="${index}"] .chip-key`);
        if (first?.querySelector(".placeholder")) first.click();
      },
      () => {
        const map = currentMap();
        if (map[index] && !map[index].from) map.splice(index, 1);
        render();
      });
  });
  return btn;
}

function addMapping(map) {
  map.push({ from: "", macro: newMacro() });
  render();
  document.querySelector(`.capture[data-kind="trigger"][data-index="${map.length - 1}"]`)?.click();
  document.querySelector(".main").scrollTop = 1e6;
}
