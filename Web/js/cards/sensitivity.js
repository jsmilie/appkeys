import { scheduleSave } from "../bridge.js";
import { el } from "../dom.js";
import { MAX_COOLDOWN, MAX_EVERY } from "../keys.js";

/** Wheel and thumb wheel triggers fire once per tick, so they are the only ones that can be slowed. */
export const isWheelTrigger = (from) => /Wheel(Up|Down|Left|Right)$/i.test(from ?? "");

function numberField(label, hint, value, min, max, step, apply) {
  const input = el("input", { class: "chip-input sens-input", type: "number", min: String(min), max: String(max), step: String(step), "aria-label": label, title: hint });
  input.value = String(value);
  input.addEventListener("change", () => {
    const n = Math.min(max, Math.max(min, Math.round(Number(input.value) || min)));
    input.value = String(n);
    apply(n);
    scheduleSave();
  });
  return el("label", { class: "sens-field" }, el("span", { class: "note" }, label), input);
}

/** Two limits for a wheel-type trigger: a minimum gap between fires and a divider. 0 and 1 mean unchanged. */
export function sensitivityRow(macro) {
  return el("div", { class: "sens-row" },
    numberField("Min gap (ms)", "Ignore ticks that arrive sooner than this after the last one that fired. 0 is off.", macro.cooldown ?? 0, 0, MAX_COOLDOWN, 10, (n) => { macro.cooldown = n; }),
    numberField("Ticks per fire", "Fire once for this many ticks. 1 fires on every tick.", macro.every ?? 1, 1, MAX_EVERY, 1, (n) => { macro.every = n; }));
}
