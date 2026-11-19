import { scheduleSave } from "../bridge.js";
import { el } from "../dom.js";
import { WIDGETS } from "../ring/widgets.js";

/** Value cell for a widget block: value is the widget id. */
export function widgetValue(a) {
  const select = el("select", { class: "chip-input", title: "Widget", "aria-label": "Widget" },
    ...WIDGETS.map((w) => el("option", { value: w.id, ...(w.id === a.value ? { selected: "" } : {}) }, w.name)));
  select.addEventListener("change", () => { a.value = select.value; scheduleSave(); });
  return select;
}
