import { scheduleSave } from "../bridge.js";
import { el } from "../dom.js";
import { MAX_WHEEL, WHEEL_DIRECTIONS } from "../keys.js";

/** Value cell for a wheel block: direction and notch count. Hold a modifier with Hold and Release key blocks around it. */
export function wheelValue(a) {
  const direction = el("select", { class: "chip-input", "aria-label": "Wheel direction" },
    ...WHEEL_DIRECTIONS.map(([v, label]) => el("option", { value: v, ...(v === a.value ? { selected: "" } : {}) }, label)));
  direction.addEventListener("change", () => { a.value = direction.value; scheduleSave(); });

  const amount = el("input", { class: "chip-input chip-num", type: "number", min: "1", max: String(MAX_WHEEL), title: "Notches to scroll", "aria-label": "Notches to scroll", placeholder: "1" });
  amount.value = a.amount ?? "";
  amount.addEventListener("input", () => {
    if (amount.value === "") delete a.amount;
    else a.amount = Math.max(1, Math.min(MAX_WHEEL, Math.round(Number(amount.value))));
    scheduleSave();
  });

  return el("span", { class: "wheel-value" }, direction, el("span", { class: "chip-unit" }, amount, "notches"));
}
