import { scheduleSave } from "../bridge.js";
import { ICONS, el } from "../dom.js";
import { state } from "../state.js";

// Keep in sync with DpiSetup.
export const DPI = { min: 100, max: 25600, step: 50 };
const MAX_LEVELS = 8;

export const DPI_HINT = "The highlighted speed is used first. Give a button a mouse speed action to change it.";

export const snapDpi = (value) => Math.min(DPI.max, Math.max(DPI.min, Math.round(Number(value) / DPI.step) * DPI.step));

/** The speeds as chips: click one to start with it, x removes it, the box adds one. */
export function dpiEditor(setup, rerender) {
  const change = () => { scheduleSave(); rerender(); };
  const chips = setup.levels.map((level) => el("span", { class: "chip dpi-chip" + (level === setup.start ? " active" : "") },
    el("button", {
      class: "dpi-level", type: "button", "aria-pressed": String(level === setup.start), title: "Start with this speed",
      onclick: () => { setup.start = level; change(); },
    }, String(level)),
    setup.levels.length > 1 ? el("button", {
      type: "button", "aria-label": `Remove ${level}`, html: ICONS.x,
      onclick: () => {
        setup.levels = setup.levels.filter((l) => l !== level);
        if (setup.start === level) setup.start = setup.levels[0];
        change();
      },
    }) : null));
  const add = el("input", { class: "chip-input sens-input", type: "number", id: "dpi-add", min: String(DPI.min), max: String(DPI.max), step: String(DPI.step), placeholder: "Add", "aria-label": "Add a speed" });
  add.addEventListener("change", () => {
    const level = snapDpi(add.value);
    if (add.value === "" || Number.isNaN(level)) return;
    setup.levels = [...new Set([...setup.levels, level])].sort((a, b) => a - b);
    change();
  });
  return el("div", { class: "chips" }, el("span", { class: "pad-label" }, "Speeds (DPI)"), ...chips, setup.levels.length < MAX_LEVELS ? add : null);
}

/** Profile card: this profile's own speeds, or the mouse's. Hidden until a device in Settings is turned on. */
export function dpiCard(profile, rerender) {
  const device = (state.config.devices ?? []).find((d) => d.enabled);
  if (!device) return null;
  const box = el("input", { type: "checkbox", id: "dpi-own" });
  box.checked = Boolean(profile.dpi);
  box.addEventListener("change", () => {
    profile.dpi = box.checked ? structuredClone(device.dpi) : null;
    scheduleSave();
    rerender();
  });
  return el("section", { class: "card pad-card" },
    el("div", { class: "card-head" }, el("div", { class: "card-title" }, "Mouse speed")),
    el("label", { class: "check-row", for: "dpi-own" }, box, "Use other speeds in this profile"),
    ...(profile.dpi ? [dpiEditor(profile.dpi, rerender), el("p", { class: "test-note" }, DPI_HINT)] : [
      el("p", { class: "test-note" }, `Uses the speeds of the ${device.name}: ${device.dpi.levels.join(", ")}.`)]));
}
