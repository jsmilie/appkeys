import { scheduleSave } from "../bridge.js";
import { el } from "../dom.js";
import { state } from "../state.js";

const LEVELS = ["Very low", "Low", "Medium", "High", "Very high"];
const DEFAULT_LEVEL = 5; // keep in sync with SwipeDetector.DefaultSensitivity

/** Settings card for how much thumb wheel rotation counts as one tick. The host applies it live. */
export function thumbWheelCard() {
  const level = () => Math.min(5, Math.max(1, Number(state.config.thumbSensitivity) || DEFAULT_LEVEL));
  const label = el("span", { class: "test-note" }, LEVELS[level() - 1]);
  const slider = el("input", { type: "range", id: "thumb-sensitivity", min: "1", max: "5", step: "1", "aria-label": "Thumb wheel sensitivity" });
  slider.value = String(level());
  slider.addEventListener("input", () => {
    state.config.thumbSensitivity = Number(slider.value);
    label.textContent = LEVELS[level() - 1];
    scheduleSave();
  });
  return el("section", { class: "card" },
    el("div", { class: "card-head" }, el("div", { class: "card-title" }, "Thumb wheel sensitivity")),
    el("p", { class: "test-note" }, "How easily the MX Master 4 thumb wheel fires. Lower the sensitivity if a light touch triggers it. Applies to every profile and mapping."),
    el("label", { class: "check-row", for: "thumb-sensitivity" }, slider, label));
}
