import { scheduleSave } from "../bridge.js";
import { el } from "../dom.js";
import { DPI, snapDpi } from "./dpi.js";

// Keep in sync with DpiActions.
const ACTIONS = [["next", "Next speed, then back to the lowest"], ["up", "Speed up"], ["down", "Speed down"], ["shift", "Shift while held"], ["set", "Set speed"]];
const DEFAULT_SPEED = 800;
const hasSpeed = (action) => action === "shift" || action === "set";

/** Value cell for a DPI block: value is the action, amount the speed for shift and set. */
export function dpiValue(a, rerender) {
  if (hasSpeed(a.value)) a.amount ??= DEFAULT_SPEED;
  const action = el("select", { class: "chip-input", "aria-label": "Mouse speed action" },
    ...ACTIONS.map(([value, label]) => el("option", { value }, label)));
  action.value = a.value;
  action.addEventListener("change", () => {
    a.value = action.value;
    if (hasSpeed(a.value)) a.amount ??= DEFAULT_SPEED; else delete a.amount;
    scheduleSave();
    rerender();
  });
  if (!hasSpeed(a.value)) return el("span", { class: "wheel-value" }, action);

  const speed = el("input", { class: "chip-input sens-input", type: "number", min: String(DPI.min), max: String(DPI.max), step: String(DPI.step), "aria-label": "Speed in DPI" });
  speed.value = String(a.amount);
  speed.addEventListener("change", () => {
    a.amount = snapDpi(speed.value || DEFAULT_SPEED);
    speed.value = String(a.amount);
    scheduleSave();
  });
  return el("span", { class: "wheel-value" }, action, el("span", { class: "chip-unit" }, speed, "DPI"));
}
