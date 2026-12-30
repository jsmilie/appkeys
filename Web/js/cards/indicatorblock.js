import { scheduleSave } from "../bridge.js";
import { el } from "../dom.js";
import { MAX_LABEL } from "../keys.js";

/** True when this macro repeats, so it shows the pointer indicator. Ring and layer macros run once. */
function repeats(macro) {
  return (macro.mode === "hold" || macro.mode === "toggle") && !macro.actions.some((a) => a.type === "ring" || a.type === "layer" || a.type === "dpi");
}

/** Keeps exactly one Indicator block, first in the list, while the macro repeats; none otherwise. Edits the list in place. */
export function syncIndicator(macro) {
  const kept = macro.actions.find((a) => a.type === "indicator");
  const rest = macro.actions.filter((a) => a.type !== "indicator");
  const next = repeats(macro) ? [kept ?? { type: "indicator", value: "" }, ...rest] : rest;
  macro.actions.splice(0, macro.actions.length, ...next);
}

export function indicatorValue(a) {
  const box = el("input", { class: "chip-input chip-text", type: "text", maxlength: String(MAX_LABEL), placeholder: "Label (optional)", "aria-label": "Indicator label" });
  box.value = a.value;
  box.addEventListener("input", () => { a.value = box.value; scheduleSave(); });
  return box;
}
