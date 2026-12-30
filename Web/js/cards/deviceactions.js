import { scheduleSave } from "../bridge.js";
import { startCapture } from "../capture.js";
import { el } from "../dom.js";
import { CLICK_BUTTONS, KEY_LABELS, MOUSE_LABELS, WHEEL_DIRECTIONS } from "../keys.js";
import { DPI, snapDpi } from "./dpi.js";

const SHIFT_SPEED = 800;
const SPEEDS = [["next", "Next speed"], ["up", "Speed up"], ["down", "Speed down"], ["shift", "Slow while held"], ["set", "Set speed"]];
/** Groups of [value, label] choices that every device can send. */
export const SHARED_ACTIONS = [
  ["Shared keys for app profiles", "tap", Array.from({ length: 12 }, (_, i) => [`F${i + 13}`, `F${i + 13}`])],
  ["Mouse clicks", "click", CLICK_BUTTONS],
  ["Scrolling", "wheel", WHEEL_DIRECTIONS],
];
export const MEDIA_KEYS = [["VolumeUp", "Volume up"], ["VolumeDown", "Volume down"], ["VolumeMute", "Mute"],
  ["MediaPlayPause", "Play/Pause"], ["MediaNextTrack", "Next track"], ["MediaPreviousTrack", "Previous track"]];
const GROUPS = [...SHARED_ACTIONS, ["Mouse speed", "dpi", SPEEDS]];
const CAPTURE = "capture";
const code = (action) => (action ? `${action.type}:${action.value}` : "");
const hasSpeed = (action) => action?.type === "dpi" && (action.value === "shift" || action.value === "set");

const lookup = (groups, action) => groups.flatMap(([, type, items]) => (type === action?.type ? items : [])).find(([value]) => value === action.value);

export function describeAction(action, groups = GROUPS) {
  if (!action) return "Nothing";
  const known = lookup(groups, action);
  return known ? known[1] : action.value.split("+").map((key) => KEY_LABELS[key] ?? key).join("+");
}

/** The list of what a button can send. The button's action is null while it does its default. */
export function actionPicker(button, rerender) {
  const apply = (action) => { button.action = action; scheduleSave(); rerender(); };
  const first = [el("option", { value: "" }, `Default (${describeAction(button.default)})`)];
  return actionSelect({ id: `device-${button.trigger}`, label: `${button.label} does`, action: button.action, groups: GROUPS, first, apply, rerender });
}

/** Dropdown of groups, with "Press a key". Returns the select, plus a speed field when the action needs one. */
export function actionSelect({ id, label: name, action: current, groups, first, apply, rerender }) {
  const listed = !current || current.type === "none" || lookup(groups, current);
  const select = el("select", { class: "process-select", id, "aria-label": name },
    ...first,
    ...groups.map(([label, type, items]) => el("optgroup", { label }, ...items.map(([value, text]) => el("option", { value: `${type}:${value}` }, text)))),
    el("optgroup", { label: "Anything else" },
      listed ? null : el("option", { value: code(current) }, describeAction(current, groups)),
      el("option", { value: CAPTURE }, "Press a key…")));
  select.value = code(current);
  select.addEventListener("change", () => {
    if (select.value === CAPTURE) return capture(select, apply, rerender);
    if (!select.value) return apply(null);
    const [type, value] = select.value.split(/:(.*)/s);
    const action = { type, value };
    apply(hasSpeed(action) ? { ...action, amount: SHIFT_SPEED } : action);
  });
  if (!hasSpeed(current)) return [select];

  const speed = el("input", { class: "chip-input sens-input", type: "number", min: String(DPI.min), max: String(DPI.max), step: String(DPI.step), "aria-label": `${name.replace(/ does$/, "")} speed in DPI` });
  speed.value = String(current.amount ?? SHIFT_SPEED);
  speed.addEventListener("change", () => apply({ ...current, amount: snapDpi(speed.value || SHIFT_SPEED) }));
  return [select, speed];
}

function capture(select, apply, rerender) {
  const box = el("button", { class: "capture", type: "button" });
  select.replaceWith(box);
  // Another mouse button is not something a button can send, so pressing one leaves the action as it was.
  startCapture(box, "output", (keys) => (keys.split("+").some((key) => MOUSE_LABELS[key]) ? rerender() : apply({ type: "tap", value: keys })), rerender, apply);
}
