import { scheduleSave } from "../bridge.js";
import { el } from "../dom.js";
import { DOUBLE_TAP_PREFIX, MOUSE_LABELS, isDoubleTap, triggerKey } from "../keys.js";
import { render } from "../render.js";

const CHEVRON = '<svg viewBox="0 0 16 16" aria-hidden="true"><path d="M5 6.5l3 3 3-3"/></svg>';

/** Double tap works for keyboard keys only. */
export const canDoubleTap = (from) => !!from && !MOUSE_LABELS[triggerKey(from).split("+").pop()];

function closeMenu(refocus) {
  const menu = document.querySelector(".gesture-menu");
  const toggle = menu?.parentElement.querySelector(".gesture-toggle");
  menu?.remove();
  toggle?.setAttribute("aria-expanded", "false");
  if (refocus) toggle?.focus();
}

const closeIfOutside = (e) => { if (!e.target.closest?.(".gesture-menu, .gesture-toggle")) closeMenu(); };
document.addEventListener("mousedown", closeIfOutside);
document.addEventListener("focusin", closeIfOutside);
document.addEventListener("keydown", (e) => { if (e.key === "Escape" && document.querySelector(".gesture-menu")) closeMenu(true); });

/** The indicator at the right end of a trigger box: a quiet arrow for Tap, "2×" for Double tap. It opens the choice between them. */
export function gestureToggle(entry, index) {
  const double = isDoubleTap(entry.from);
  // The choice stays reachable where double tap is already set, so it can be undone.
  if (!double && !canDoubleTap(entry.from)) return null;

  const pick = (value) => {
    if (value === double) return closeMenu(true);
    const key = triggerKey(entry.from);
    entry.from = value ? DOUBLE_TAP_PREFIX + key : key;
    scheduleSave();
    render();
    document.querySelector(`.row[data-row="${index}"] .gesture-toggle`)?.focus();
  };
  const option = (value, label) => el("button", {
    class: "gesture-option" + (double === value ? " active" : ""), type: "button", "aria-pressed": String(double === value), onclick: () => pick(value),
  }, label);

  const text = double ? "Double tap" : "Tap";
  const toggle = el("button", {
    class: "gesture-toggle" + (double ? " double" : ""), type: "button", title: text, "aria-label": `Trigger gesture: ${text}`, "aria-expanded": "false",
    onclick: () => {
      const open = toggle.getAttribute("aria-expanded") === "true";
      closeMenu();
      if (open) return;
      toggle.setAttribute("aria-expanded", "true");
      toggle.after(el("div", { class: "gesture gesture-menu", role: "group", "aria-label": "Trigger gesture" }, option(false, "Tap"), option(true, "Double tap")));
      toggle.parentElement.querySelector(".gesture-option.active").focus();
    },
  }, double ? "2×" : el("span", { html: CHEVRON }));
  return toggle;
}
