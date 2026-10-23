import { scheduleSave } from "../bridge.js";
import { el } from "../dom.js";
import { MAX_WHEEL, WHEEL_DIRECTIONS, WHEEL_MODS } from "../keys.js";

/** Value cell for a wheel block: direction, notch count, and modifier toggles held during the scroll. */
export function wheelValue(a) {
  const direction = el("select", { class: "chip-input", "aria-label": "Wheel direction" },
    ...WHEEL_DIRECTIONS.map(([v, label]) => el("option", { value: v, ...(v === a.value ? { selected: "" } : {}) }, label)));
  direction.addEventListener("change", () => { a.value = direction.value; scheduleSave(); });

  const amount = el("input", { class: "chip-input chip-num", type: "number", min: "1", max: String(MAX_WHEEL), title: "Notches to scroll", "aria-label": "Notches to scroll", placeholder: "1" });
  amount.value = a.amount ?? "";
  amount.addEventListener("input", () => {
    if (amount.value === "") delete a.amount;
    else a.amount = Math.max(1, Math.min(MAX_WHEEL, Math.round(Number(amount.value))));
    scheduleSave();
  });

  const held = () => (a.mods ?? "").split("+").filter(Boolean);
  const toggles = WHEEL_MODS.map((mod) => {
    const btn = el("button", { class: "mod-toggle", type: "button", "aria-pressed": String(held().includes(mod)), title: `Hold ${mod} while scrolling` }, mod);
    btn.addEventListener("click", () => {
      const next = held().includes(mod) ? held().filter((m) => m !== mod) : WHEEL_MODS.filter((m) => m === mod || held().includes(m));
      if (next.length) a.mods = next.join("+"); else delete a.mods;
      btn.setAttribute("aria-pressed", String(next.includes(mod)));
      scheduleSave();
    });
    return btn;
  });

  return el("span", { class: "wheel-value" }, direction, el("span", { class: "chip-unit" }, amount, "notches"),
    el("span", { class: "chip-unit", title: "Keys held down while the scroll happens, like holding Ctrl while using the wheel to zoom" }, "while holding"), ...toggles);
}
