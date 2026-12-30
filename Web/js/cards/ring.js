import { scheduleSave } from "../bridge.js";
import { el } from "../dom.js";
import { state } from "../state.js";
import { thumbWheelRows } from "./thumbwheel.js";

/** Settings card for the MX Master 4: its extra controls and thumb wheel. The host does the HID++ work; this only stores the switch. */
export function ringCard() {
  const box = el("input", { type: "checkbox", id: "ring-toggle" });
  box.checked = state.config.actionsRing !== false;
  box.addEventListener("change", () => {
    state.config.actionsRing = box.checked;
    scheduleSave();
  });
  return el("section", { class: "card pad-card" },
    el("div", { class: "card-head" }, el("div", { class: "card-title" }, "MX Master 4")),
    el("p", { class: "test-note" }, "AppKeys takes over the Actions Ring button, MX Red, MX button1, MX button2 and the thumb wheel so you can map them like any key (they appear by name when you capture a trigger). A thumb wheel notch counts as one press. Remove their bindings in Logi Options+ first, or both will react. The controls return to normal when AppKeys exits."),
    el("label", { class: "check-row", for: "ring-toggle" }, box, "Use these MX Master 4 controls as triggers"),
    ...thumbWheelRows());
}
