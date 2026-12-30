import { scheduleSave } from "../bridge.js";
import { startCapture } from "../capture.js";
import { ICONS, el } from "../dom.js";
import { MOUSE_LABELS, canonicalTrigger, compareTriggers, DOUBLE_TAP_PREFIX, isDoubleTap, triggerKey } from "../keys.js";
import { render } from "../render.js";
import { currentMap, state } from "../state.js";
import { keycaps } from "./keycaps.js";
import { editLayerTabs } from "./layers.js";
import { macroCell, newMacro } from "./macro.js";

// The row being edited keeps the position of its old trigger until focus leaves it, so it does not jump mid-edit.
let pinned = null;

const sortedIndexes = (map) => {
  const shown = (m) => (pinned?.entry === m ? pinned.from : m.from);
  return map.map((_, i) => i).sort((a, b) => {
    const [ta, tb] = [shown(map[a]), shown(map[b])];
    if (!ta || !tb) return !ta - !tb || a - b;
    return compareTriggers(ta, tb) || a - b;
  });
};

// Clicking or tabbing outside the edited row releases it so it sorts into place.
function releaseIfOutside(target) {
  if (!pinned || document.querySelector(".capturing")) return;
  const row = target?.closest?.(".row");
  const index = currentMap().indexOf(pinned.entry);
  if (row && row.dataset.row === String(index)) return;
  pinned = null;
  render();
}
document.addEventListener("click", (e) => releaseIfOutside(e.target));
document.addEventListener("focusin", (e) => releaseIfOutside(e.target));

export function remapsCard(map) {
  const counts = {};
  const trigger = (m) => canonicalTrigger(m.from);
  map.forEach((m) => { if (m.from) counts[trigger(m)] = (counts[trigger(m)] ?? 0) + 1; });

  const rows = sortedIndexes(map).map((i) => {
    const m = map[i];
    const from = captureButton(m, counts[trigger(m)] > 1, i);
    return el("div", { class: "row", "data-row": String(i) },
      from, el("span", { class: "arrow", html: ICONS.arrow }), macroCell(m, i),
      el("button", { class: "icon-btn", "aria-label": "Delete remap", html: ICONS.trash, onclick: () => { map.splice(i, 1); scheduleSave(); render(); } }));
  });

  const second = state.layerTab === 2;
  return el("section", { class: "card" },
    el("div", { class: "card-head" },
      el("div", { class: "card-title" }, "Remaps"),
      el("div", { class: "card-hint" }, second ? "Only these apply while Layer 2 is active. Unmapped keys pass through." : "Click a box, then press the input"),
      editLayerTabs()),
    map.length
      ? el("div", {}, el("div", { class: "row-head" }, el("span", {}, "When I press"), el("span"), el("span", {}, "Do"), el("span")), el("div", { class: "rows" }, ...rows))
      : el("div", { class: "empty" }, second ? "No Layer 2 remaps yet." : "No remaps yet."),
    el("button", { class: "btn primary add-row", onclick: () => addMapping(map) }, el("span", { html: ICONS.plus }), "Add remap"));
}

function captureButton(entry, duplicate, index) {
  const gesture = el("div", { class: "gesture", role: "group", "aria-label": "Trigger gesture" });
  const setGesture = (value) => {
    const key = triggerKey(entry.from);
    entry.from = value === "double" ? DOUBLE_TAP_PREFIX + key : key;
    scheduleSave();
    render();
  };
  for (const [value, label] of [["single", "Tap"], ["double", "Double tap"]]) {
    gesture.append(el("button", {
      class: "gesture-option" + ((isDoubleTap(entry.from) === (value === "double")) ? " active" : ""),
      type: "button", "aria-pressed": String(isDoubleTap(entry.from) === (value === "double")),
      onclick: () => { if (isDoubleTap(entry.from) !== (value === "double")) setGesture(value); },
    }, label));
  }
  const btn = el("button", { class: "capture" + (duplicate ? " dup" : ""), title: duplicate ? "Another remap uses this trigger" : "", "data-kind": "trigger", "data-index": String(index) }, ...keycaps(entry.from));
  // Double tap works for keyboard keys only; the choice stays visible where it is already set so it can be undone.
  const keyboard = isDoubleTap(entry.from) || !MOUSE_LABELS[entry.from?.split("+").pop()];
  const picker = el("div", { class: "trigger-picker" }, btn, keyboard ? gesture : null);
  btn.addEventListener("click", () => {
    if (btn.classList.contains("capturing")) return;
    if (pinned?.entry !== entry) pinned = { entry, from: entry.from };
    startCapture(btn, "trigger",
      (v) => {
        entry.from = gesture.value === "double" ? DOUBLE_TAP_PREFIX + v : v;
        scheduleSave();
        render();
        // After a new trigger, jump straight to the first block when it is still empty.
        const first = document.querySelector(`.macro[data-index="${index}"] .chip-key`);
        if (first?.querySelector(".placeholder")) first.click();
      },
      () => {
        const map = currentMap();
        if (map[index] && !map[index].from) map.splice(index, 1);
        pinned = null;
        render();
      });
  });
  return picker;
}

function addMapping(map) {
  map.push({ from: "", macro: newMacro() });
  render();
  document.querySelector(`.capture[data-kind="trigger"][data-index="${map.length - 1}"]`)?.click();
  document.querySelector(".main").scrollTop = 1e6;
}
