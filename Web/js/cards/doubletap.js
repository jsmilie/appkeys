import { scheduleSave } from "../bridge.js";
import { el } from "../dom.js";
import { DEFAULT_DOUBLE_TAP_WINDOW } from "../keys.js";
import { state } from "../state.js";

const MIN = 100;
const MAX = 1000;

export function doubleTapCard() {
  const value = () => Math.min(MAX, Math.max(MIN, Number(state.config.doubleTapWindow) || DEFAULT_DOUBLE_TAP_WINDOW));
  const readout = el("span", { class: "test-note" }, `${value()} ms`);
  const slider = el("input", { type: "range", min: String(MIN), max: String(MAX), step: "10", value: String(value()), id: "double-tap-window", "aria-label": "Double-tap interval" });
  slider.addEventListener("input", () => {
    state.config.doubleTapWindow = Number(slider.value);
    readout.textContent = `${value()} ms`;
    scheduleSave();
  });
  return el("section", { class: "card" },
    el("div", { class: "card-head" }, el("div", { class: "card-title" }, "Keyboard double tap")),
    el("p", { class: "test-note" }, "Maximum time between the first key release and the second key press. A single tap waits this long before its fallback runs."),
    el("label", { class: "check-row", for: "double-tap-window" }, slider, readout));
}
