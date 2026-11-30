import { el } from "../dom.js";
import { STYLES } from "./layout.js";

/** Shared by the Ring settings dialog and the ring look widget. `changed` runs after every edit; `refresh` re-renders the host so the Customize controls show or hide. */
export const lockAttr = (global) => global ? {} : { disabled: "" };

/** A group of buttons where one is pressed; pressing updates the group in place so focus stays put. */
export function choiceGroup(label, options, current, global, pick, makeButton) {
  const buttons = options.map(([id, name]) => {
    const button = makeButton(id, name);
    button.dataset.id = id;
    button.classList.toggle("on", id === current);
    button.setAttribute("aria-pressed", String(id === current));
    if (!global) button.disabled = true;
    button.addEventListener("click", () => {
      pick(id);
      buttons.forEach((b) => { const on = b.dataset.id === id; b.classList.toggle("on", on); b.setAttribute("aria-pressed", String(on)); });
    });
    return button;
  });
  return el("div", { class: "choice-group", role: "group", "aria-label": label }, ...buttons);
}

function swatch(id, name) {
  return el("button", { class: "style-swatch", "data-style": id, title: name },
    el("span", { class: "swatch-nodes" }, el("span", { class: "swatch-dot" }), el("span", { class: "swatch-dot hot" })),
    el("span", { class: "swatch-name" }, name));
}

export function styleField(ring, global, changed, refresh) {
  const group = choiceGroup("Style", STYLES, ring.style, global, (id) => { ring.style = id; changed(); refresh(); }, swatch);
  return el("div", { class: "field" }, el("span", { class: "lbl" }, "Style"), group);
}

export function switchRow(label, on, global, set) {
  const input = el("input", { class: "switch", type: "checkbox", role: "switch", ...(on ? { checked: "" } : {}), ...lockAttr(global) });
  input.addEventListener("change", () => set(input.checked));
  return el("label", { class: "field-row" }, el("span", {}, label), input);
}

export function customLook(ring, global, changed, refresh) {
  const mode = el("select", { class: "chip-input", "aria-label": "Fill", ...lockAttr(global) },
    el("option", { value: "gradient" }, "Two-color gradient"),
    el("option", { value: "solid" }, "Solid color"));
  mode.value = ring.customGradient === false ? "solid" : "gradient";
  mode.addEventListener("change", () => { ring.customGradient = mode.value === "gradient"; changed(); refresh(); });
  const color = (label, key) => {
    const input = el("input", { type: "color", value: ring[key], "aria-label": label, ...lockAttr(global) });
    input.addEventListener("input", () => { ring[key] = input.value.toUpperCase(); changed(); });
    return el("label", { class: "field-row" }, el("span", {}, label), input);
  };
  const transparency = el("input", { class: "range", type: "range", min: "0", max: "100", value: String(ring.customTransparency ?? 15), "aria-label": "Transparency", ...lockAttr(global) });
  const readout = el("span", { class: "range-value" }, `${transparency.value}%`);
  transparency.addEventListener("input", () => { ring.customTransparency = Number(transparency.value); readout.textContent = `${transparency.value}%`; changed(); });
  return el("div", { class: "custom-look" },
    el("div", { class: "field-row" }, el("span", {}, "Fill"), mode),
    color("Top color", "customTop"),
    ring.customGradient !== false ? color("Bottom color", "customBottom") : null,
    el("label", { class: "field-row" }, el("span", {}, "Transparency"), el("span", { class: "range-wrap" }, transparency, readout)));
}
