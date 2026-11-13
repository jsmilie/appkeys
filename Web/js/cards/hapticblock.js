import { scheduleSave } from "../bridge.js";
import { el } from "../dom.js";
import { DEFAULT_HAPTIC_LEVEL, WAVEFORM_NAMES } from "../keys.js";

const WAVEFORMS = WAVEFORM_NAMES.map((name, id) => [id, name]);

/** Waveform select and intensity input shared by the haptic block and the ring settings. `target` holds the fields. */
export function hapticControls(target, { wave, level }, onChange = scheduleSave, locked = false) {
  const lock = locked ? { disabled: "" } : {};
  const waveform = el("select", { class: "chip-input", title: "Waveform", "aria-label": "Haptic waveform", ...lock },
    ...WAVEFORMS.map(([w, name]) => el("option", { value: String(w), ...(String(target[wave]) === String(w) ? { selected: "" } : {}) }, name)));
  waveform.addEventListener("change", () => { target[wave] = wave === "value" ? waveform.value : Number(waveform.value); onChange(); });

  const intensity = el("input", { class: "chip-input chip-num", type: "number", min: "0", max: "100", title: "Intensity 0 to 100", "aria-label": "Haptic intensity", placeholder: String(DEFAULT_HAPTIC_LEVEL), ...lock });
  intensity.value = target[level] ?? "";
  intensity.addEventListener("input", () => {
    if (intensity.value === "") delete target[level];
    else target[level] = Math.max(0, Math.min(100, Math.round(Number(intensity.value))));
    onChange();
  });
  return [waveform, el("span", { class: "chip-unit" }, intensity, "intensity")];
}

/** Value cell for a haptic block: value is the waveform, amount the intensity. */
export function hapticValue(a) {
  return el("span", { class: "wheel-value" }, ...hapticControls(a, { wave: "value", level: "amount" }));
}
