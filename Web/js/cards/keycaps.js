import { el } from "../dom.js";
import { KEY_LABELS, MOUSE_LABELS, triggerKey } from "../keys.js";

export function keycaps(token) {
  if (!token) return [el("span", { class: "placeholder" }, "Click to set")];
  const out = [];
  triggerKey(token).split("+").forEach((part, i) => {
    if (i) out.push(el("span", { class: "plus" }, "+"));
    const mouse = MOUSE_LABELS[part];
    out.push(el("span", { class: mouse ? "key mouse" : "key" }, mouse ?? KEY_LABELS[part] ?? part));
  });
  return out;
}
