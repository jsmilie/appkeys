import { scheduleSave } from "../bridge.js";
import { startCapture } from "../capture.js";
import { el } from "../dom.js";
import { CLICK_BUTTONS, KEY_LABELS, MOUSE_LABELS, WHEEL_DIRECTIONS } from "../keys.js";
import { DPI, snapDpi } from "./dpi.js";

const SHIFT_SPEED = 800;
const SPEEDS = [["next", "Next speed"], ["up", "Speed up"], ["down", "Speed down"], ["shift", "Slow while held"], ["set", "Set speed"]];
const GROUPS = [
  ["Shared keys for app profiles", "tap", Array.from({ length: 12 }, (_, i) => [`F${i + 13}`, `F${i + 13}`])],
  ["Mouse clicks", "click", CLICK_BUTTONS],
  ["Scrolling", "wheel", WHEEL_DIRECTIONS],
  ["Mouse speed", "dpi", SPEEDS],
];
const CAPTURE = "capture";
const code = (action) => (action ? `${action.type}:${action.value}` : "");
const hasSpeed = (action) => action?.type === "dpi" && (action.value === "shift" || action.value === "set");

export function describeAction(action) {
  if (!action) return "Nothing";
  const known = GROUPS.find(([, type]) => type === action.type)?.[2].find(([value]) => value === action.value);
  return known ? known[1] : action.value.split("+").map((key) => KEY_LABELS[key] ?? key).join("+");
}

/** The list of what a button can send. The button's action is null while it does its default. */
export function actionPicker(button, rerender) {
  const apply = (action) => { button.action = action; scheduleSave(); rerender(); };
  const listed = GROUPS.some(([, type, items]) => type === button.action?.type && items.some(([value]) => value === button.action.value));
  const select = el("select", { class: "process-select", id: `device-${button.trigger}`, "aria-label": `${button.label} does` },
    el("option", { value: "" }, `Default (${describeAction(button.default)})`),
    ...GROUPS.map(([label, type, items]) => el("optgroup", { label }, ...items.map(([value, text]) => el("option", { value: `${type}:${value}` }, text)))),
    el("optgroup", { label: "Anything else" },
      button.action && !listed ? el("option", { value: code(button.action) }, describeAction(button.action)) : null,
      el("option", { value: CAPTURE }, "Press a key…")));
  select.value = code(button.action);
  select.addEventListener("change", () => {
    if (select.value === CAPTURE) return capture(select, apply, rerender);
    if (!select.value) return apply(null);
    const [type, value] = select.value.split(/:(.*)/s);
    const action = { type, value };
    apply(hasSpeed(action) ? { ...action, amount: SHIFT_SPEED } : action);
  });
  if (!hasSpeed(button.action)) return [select];

  const speed = el("input", { class: "chip-input sens-input", type: "number", min: String(DPI.min), max: String(DPI.max), step: String(DPI.step), "aria-label": `${button.label} speed in DPI` });
  speed.value = String(button.action.amount ?? SHIFT_SPEED);
  speed.addEventListener("change", () => apply({ ...button.action, amount: snapDpi(speed.value || SHIFT_SPEED) }));
  return [select, speed];
}

function capture(select, apply, rerender) {
  const box = el("button", { class: "capture", type: "button" });
  select.replaceWith(box);
  // Another mouse button is not something a button can send, so pressing one leaves the action as it was.
  startCapture(box, "output", (keys) => (keys.split("+").some((key) => MOUSE_LABELS[key]) ? rerender() : apply({ type: "tap", value: keys })), rerender, apply);
}
