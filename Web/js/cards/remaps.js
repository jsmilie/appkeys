import { scheduleSave } from "../bridge.js";
import { startCapture } from "../capture.js";
import { ICONS, el } from "../dom.js";
import { KEY_LABELS, MAX_TEXT, MOUSE_LABELS, canonicalTrigger } from "../keys.js";
import { render } from "../render.js";
import { currentMap } from "../state.js";

function keycaps(token) {
  if (!token) return [el("span", { class: "placeholder" }, "Click to set")];
  const out = [];
  token.split("+").forEach((part, i) => {
    if (i) out.push(el("span", { class: "plus" }, "+"));
    const mouse = MOUSE_LABELS[part];
    out.push(el("span", { class: mouse ? "key mouse" : "key" }, mouse ?? KEY_LABELS[part] ?? part));
  });
  return out;
}

export function remapsCard(map) {
  const counts = {};
  const trigger = (m) => canonicalTrigger(m.from);
  map.forEach((m) => { if (m.from) counts[trigger(m)] = (counts[trigger(m)] ?? 0) + 1; });

  const rows = map.map((m, i) => {
    const from = captureButton(m.from, counts[trigger(m)] > 1, "trigger", (v) => { m.from = v; }, i);
    const output = outputCell(m, i);
    return el("div", { class: "row" },
      from, el("span", { class: "arrow", html: ICONS.arrow }), output,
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

const OUTPUT_TYPES = [["key", "Key"], ["text", "Text"]];

function outputCell(m, index) {
  const type = m.type || "key";
  const select = el("select", { class: "type-select", "aria-label": "Output type" },
    ...OUTPUT_TYPES.map(([value, label]) => el("option", { value, ...(value === type ? { selected: "" } : {}) }, label)));
  select.addEventListener("change", () => {
    m.type = select.value === "key" ? undefined : select.value;
    m.to = "";
    scheduleSave();
    render();
  });

  const value = type === "text"
    ? textBox(m, index)
    : captureButton(m.to, false, "output", (v) => { m.to = v; }, index);
  return el("div", { class: "out-cell" }, select, value);
}

function textBox(m, index) {
  const box = el("textarea", { class: "text-out", rows: "1", maxlength: String(MAX_TEXT), placeholder: "Text to type", "aria-label": "Text to type", "data-index": String(index) });
  const fit = () => { box.rows = Math.min(4, box.value.split("\n").length); };
  box.value = m.to;
  fit();
  box.addEventListener("input", () => { m.to = box.value; fit(); scheduleSave(); });
  return box;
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
        if (kind === "trigger") {
          const capture = document.querySelector(`.capture[data-kind="output"][data-index="${index}"]`);
          if (capture) capture.click();
          else document.querySelector(`.text-out[data-index="${index}"]`)?.focus();
        }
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
