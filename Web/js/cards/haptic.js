import { send } from "../bridge.js";
import { el } from "../dom.js";
import { WAVEFORM_NAMES } from "../keys.js";

const DEFAULT_LEVEL = 50;

/** Settings test bench for the MX Master 4 haptic motor. Nothing here is saved; the ring and macro blocks own their own settings. */
export function hapticCard() {
  let level = DEFAULT_LEVEL;
  const readout = el("span", { class: "haptic-level" }, String(level));
  const slider = el("input", { type: "range", min: "0", max: "100", step: "5", value: String(level), id: "haptic-level", "aria-label": "Haptic intensity" });
  slider.addEventListener("input", () => {
    level = Number(slider.value);
    readout.textContent = String(level);
  });
  slider.addEventListener("change", () => send({ type: "haptic", waveform: -1, level }));
  return el("section", { class: "card" },
    el("div", { class: "card-head" }, el("div", { class: "card-title" }, "Haptic test bench")),
    el("p", { class: "test-note" }, "Feel the MX Master 4 haptic motor. Pick an intensity, then press a waveform to play it. Settings here are not saved and do not change the ring or any remap. Needs the MX Master 4 controls turned on in the Devices tab."),
    el("label", { class: "check-row", for: "haptic-level" }, "Intensity", slider, readout),
    el("div", { class: "test-actions" },
      ...WAVEFORM_NAMES.map((name, waveform) =>
        el("button", { class: "btn", onclick: () => send({ type: "haptic", waveform, level }) }, name))));
}
