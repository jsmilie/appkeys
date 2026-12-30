import { scheduleSave } from "../bridge.js";
import { startCapture } from "../capture.js";
import { ICONS, el } from "../dom.js";
import { CLICK_BUTTONS, DEFAULT_DELAY, MAX_TEXT } from "../keys.js";
import { render } from "../render.js";
import { openRingEditor } from "../ring/editor.js";
import { state } from "../state.js";
import { appValue } from "./appblock.js";
import { dpiValue } from "./dpiblock.js";
import { hapticValue } from "./hapticblock.js";
import { indicatorValue, syncIndicator } from "./indicatorblock.js";
import { keycaps } from "./keycaps.js";
import { keyPicker } from "./keypicker.js";
import { clipButtons } from "./macroclip.js";
import { isWheelTrigger, sensitivityRow } from "./sensitivity.js";
import { wheelValue } from "./wheel.js";
import { widgetValue } from "./widgetblock.js";

const BLOCKS = [["tap", "Tap key"], ["down", "Hold key"], ["up", "Release key"], ["text", "Type text"], ["delay", "Wait"], ["click", "Mouse click"], ["wheel", "Mouse wheel"], ["app", "Run or focus app"], ["haptic", "Haptic pulse"], ["widget", "Run widget"], ["ring", "Show action ring"], ["layer", "Switch layer"], ["dpi", "Mouse speed (DPI)"]];
const LABELS = { tap: "Tap", down: "Hold", up: "Release", text: "Type", delay: "Wait", click: "Click", wheel: "Wheel", app: "App", haptic: "Haptic", widget: "Widget", ring: "Ring", layer: "Layer 2", dpi: "DPI", indicator: "Label" };
const MODES = [["once", "Run once"], ["hold", "Repeat while held"], ["toggle", "Toggle on or off"]];
// A layer block runs once per press, so Hold means "layer on while held" and Toggle does not apply.
const LAYER_MODES = [["once", "Run once"], ["hold", "Momentary (while held)"]];
const LAYER_ACTIONS = [["on", "On"], ["off", "Off"], ["flip", "Flip"]];

const KEY_BLOCKS = new Set(["tap", "down", "up"]);

export function newMacro() {
  return { mode: "once", actions: [] };
}

/** The chip row for one mapping: one chip per block, an add menu, and the run mode. A ring slot's macro (opts.slot) has no ring block and always runs once. */
export function macroCell(m, index, opts = {}) {
  const macro = m.macro;
  if (!opts.slot) syncIndicator(macro);
  const change = () => { scheduleSave(); render(); };

  const chips = macro.actions.map((a, i) => chip(macro, a, i, index, change));
  const add = el("select", { class: "type-select add-block", "aria-label": "Add block" },
    el("option", { value: "", hidden: "" }, "+ Add block"),
    ...BLOCKS.filter(([value]) => !(opts.slot && (value === "ring" || value === "layer" || value === "dpi"))).map(([value, label]) => el("option", { value }, label)));
  add.addEventListener("change", () => {
    if (!add.value) return;
    macro.actions.push(newBlock(add.value));
    // A held key should always be released, so the pair is added together; the Release is filled when the Hold's key is captured.
    if (add.value === "down") macro.actions.push(newBlock("up"));
    scheduleSave();
    render();
    const last = macro.actions.length - (add.value === "down" ? 2 : 1);
    document.querySelector(`.macro[data-index="${index}"] .block[data-step="${last}"] .capture`)?.click();
    document.querySelector(`.macro[data-index="${index}"] .block[data-step="${last}"] input`)?.focus();
  });

  const hasLayer = macro.actions.some((a) => a.type === "layer");
  if (hasLayer && macro.mode === "toggle") macro.mode = "once";
  const mode = el("select", { class: "type-select", "aria-label": "Run mode" },
    ...(hasLayer ? LAYER_MODES : MODES).map(([value, label]) => el("option", { value, ...(value === macro.mode ? { selected: "" } : {}) }, label)));
  mode.addEventListener("change", () => { macro.mode = mode.value; scheduleSave(); render(); });

  // A ring block is the whole macro: nothing can be added and it always runs once.
  if (macro.actions.some((a) => a.type === "ring")) {
    macro.mode = "once";
    mode.value = "once";
    add.disabled = true;
    mode.disabled = true;
  }

  // Speed changes happen once per press. With a layer block, "while held" still makes sense for the layer.
  if (macro.actions.some((a) => a.type === "dpi") && !hasLayer) {
    macro.mode = "once";
    mode.value = "once";
    mode.disabled = true;
  }

  return el("div", { class: "macro", "data-index": String(index) },
    el("div", { class: "blocks" }, ...chips),
    el("div", { class: "macro-foot" }, add, ...clipButtons(macro, opts.slot), opts.slot ? null : mode),
    !opts.slot && isWheelTrigger(m.from) ? sensitivityRow(macro) : null);
}

function newBlock(type) {
  const defaults = { delay: "100", click: CLICK_BUTTONS[0][0], wheel: "down", ring: "ring", haptic: "1", widget: "mic", layer: "on", dpi: "next" };
  return { type, value: defaults[type] ?? "" };
}

function chip(macro, a, i, index, change) {
  if (a.type === "indicator") {
    const label = el("span", { class: "chip-type", title: "Shows this label next to the pointer dot while the macro runs" }, LABELS.indicator);
    return el("div", { class: "block", "data-step": String(i) }, el("span", { "aria-hidden": "true" }), label, indicatorValue(a));
  }
  const remove = el("button", { class: "chip-x", "aria-label": "Remove block", html: ICONS.x, onclick: () => { macro.actions.splice(i, 1); change(); } });
  const unreleased = a.type === "down" && a.value && !macro.actions.slice(i + 1).some((b) => b.type === "up" && b.value === a.value);
  const type = el("span", { class: unreleased ? "chip-type warn" : "chip-type" }, LABELS[a.type]);
  if (unreleased) type.title = "Stays held, so later taps get these modifiers, until the macro stops. Add a Release block with the same key.";
  const body = [grip(macro, i, change), type, value(a, index, macro)];
  if (a.type !== "delay" && a.type !== "ring") body.push(pause(a));
  return el("div", { class: "block", "data-step": String(i) }, ...body, remove);
}

/** Drag handle; dropping on another block moves this one to that position. */
function grip(macro, i, change) {
  const handle = el("span", { class: "grip", draggable: "true", title: "Drag to reorder", "aria-hidden": "true" }, "\u22EE\u22EE");
  handle.addEventListener("dragstart", (e) => {
    const block = handle.closest(".block");
    e.dataTransfer.effectAllowed = "move";
    e.dataTransfer.setData("text/plain", String(i));
    e.dataTransfer.setDragImage(block, 0, 0);
    block.classList.add("dragging");
  });
  handle.addEventListener("dragend", () => handle.closest(".block")?.classList.remove("dragging"));

  const block = () => handle.closest(".block");
  queueMicrotask(() => {
    const target = block();
    if (!target) return;
    target.addEventListener("dragover", (e) => { e.preventDefault(); e.dataTransfer.dropEffect = "move"; target.classList.add("drop-target"); });
    target.addEventListener("dragleave", () => target.classList.remove("drop-target"));
    target.addEventListener("drop", (e) => {
      e.preventDefault();
      target.classList.remove("drop-target");
      const from = Number(e.dataTransfer.getData("text/plain"));
      if (Number.isNaN(from) || from === i) return;
      const [moved] = macro.actions.splice(from, 1);
      macro.actions.splice(i, 0, moved);
      change();
    });
  });
  return handle;
}

function value(a, index, macro) {
  if (KEY_BLOCKS.has(a.type)) return keyButton(a, macro);
  if (a.type === "click") {
    const select = el("select", { class: "chip-input", "aria-label": "Mouse button" },
      ...CLICK_BUTTONS.map(([v, label]) => el("option", { value: v, ...(v === a.value ? { selected: "" } : {}) }, label)));
    select.addEventListener("change", () => { a.value = select.value; scheduleSave(); });
    return select;
  }
  if (a.type === "wheel") return wheelValue(a);
  if (a.type === "app") return appValue(a, render);
  if (a.type === "haptic") return hapticValue(a);
  if (a.type === "widget") return widgetValue(a);
  if (a.type === "dpi") return dpiValue(a, render);
  if (a.type === "layer") {
    const select = el("select", { class: "chip-input", "aria-label": "Layer 2 action" },
      ...LAYER_ACTIONS.map(([v, label]) => el("option", { value: v, ...(v === a.value ? { selected: "" } : {}) }, label)));
    select.addEventListener("change", () => { a.value = select.value; scheduleSave(); });
    return select;
  }
  if (a.type === "ring") {
    return el("span", { class: "ring-block" }, "Show Action Ring",
      el("button", { class: "btn", "aria-label": "Open the Action Ring editor", onclick: () => openRingEditor(state.sel) }, "Options"));
  }
  if (a.type === "delay") return numberInput(a, "value", "Wait in milliseconds", "ms", 100);
  const box = el("input", { class: "chip-input chip-text", type: "text", maxlength: String(MAX_TEXT), placeholder: "Text to type", "aria-label": "Text to type" });
  box.value = a.value;
  box.addEventListener("input", () => { a.value = box.value; scheduleSave(); });
  return box;
}

function keyButton(a, macro) {
  const btn = el("button", { class: "capture chip-key" }, ...keycaps(a.value));
  const apply = (v) => {
    const next = macro.actions[macro.actions.indexOf(a) + 1];
    if (a.type === "down" && !a.value && next?.type === "up" && !next.value) next.value = v;
    a.value = v;
    scheduleSave();
    render();
  };
  btn.addEventListener("click", () => {
    if (btn.classList.contains("capturing")) return;
    // Only a Tap block can turn into a click or wheel block; Hold and Release need a key.
    const onMouse = a.type === "tap" ? (block) => { Object.assign(a, block); delete a.amount; scheduleSave(); render(); } : undefined;
    startCapture(btn, "output", apply, () => render(), onMouse);
  });
  return el("span", { class: "key-pick" }, btn, keyPicker(apply));
}

function pause(a) {
  return numberInput(a, "delay", "Pause after this block, in milliseconds", "ms", DEFAULT_DELAY);
}

function numberInput(a, field, label, unit, fallback) {
  const input = el("input", { class: "chip-input chip-num", type: "number", min: "0", max: "60000", title: label, "aria-label": label, placeholder: String(fallback) });
  input.value = a[field] ?? "";
  input.addEventListener("input", () => {
    const n = input.value === "" ? undefined : Math.max(0, Math.min(60000, Number(input.value)));
    if (field === "value") a.value = String(n ?? fallback); else if (n === undefined) delete a.delay; else a.delay = n;
    scheduleSave();
  });
  return el("span", { class: field === "value" ? "chip-unit chip-wait" : "chip-unit" }, input, unit);
}
