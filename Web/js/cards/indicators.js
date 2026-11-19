import { scheduleSave } from "../bridge.js";
import { el } from "../dom.js";
import { state } from "../state.js";

/** Settings card for the pointer dot shown while a repeating macro types text. The tray state is always on. */
export function indicatorCard() {
  const box = el("input", { type: "checkbox", id: "overlay-toggle" });
  box.checked = state.config.showMacroOverlay !== false;
  box.addEventListener("change", () => {
    state.config.showMacroOverlay = box.checked;
    scheduleSave();
  });
  return el("section", { class: "card" },
    el("div", { class: "card-head" }, el("div", { class: "card-title" }, "Macro indicator")),
    el("p", { class: "test-note" }, "The tray icon always shows when a repeating macro runs. This adds a dot next to the mouse pointer for macros that type text, with a countdown during long waits."),
    el("label", { class: "check-row", for: "overlay-toggle" }, box, "Show the dot near the pointer"));
}
