import { ICONS, el } from "../dom.js";
import { MODIFIER_CODES, MOUSE_LABELS, canonicalTrigger, isDoubleTap, keyName, triggerKey } from "../keys.js";
import { render } from "../render.js";
import { currentMap, state } from "../state.js";
import { addMapping } from "./remaps.js";

const HIT_MS = 2500;
const MODS = ["Ctrl", "Shift", "Alt", "Win"];
// These move around the page or operate its controls, with or without modifiers, so they never jump.
const PAGE_KEYS = new Set(["Tab", "Enter", "NumpadEnter", "Space", "Escape", "ArrowUp", "ArrowDown", "ArrowLeft", "ArrowRight",
  "PageUp", "PageDown", "Home", "End", "Backspace", "Delete", "ContextMenu"]);
const OFFERED = /^F(1[3-9]|2[0-4])$/;

let held = [];
let hitTimer = 0;

const busy = () => state.page !== "profiles" || state.ring.open || document.querySelector(".capturing, .modal-scrim")
  || document.activeElement?.closest?.("input, select, textarea, [contenteditable]");

/** Row index for a key, chosen like the engine does: all held modifiers first, then fewer. */
function find(map, key) {
  const triggers = map.map((m) => canonicalTrigger(triggerKey(m.from) ?? ""));
  const subsets = Array.from({ length: 2 ** held.length }, (_, bits) => held.filter((_, i) => bits >> i & 1)).sort((a, b) => b.length - a.length);
  for (const mods of subsets) {
    const wanted = canonicalTrigger([...mods, key].join("+"));
    const hits = triggers.flatMap((trigger, i) => (trigger === wanted ? [i] : []));
    if (hits.length) return hits.find((i) => !isDoubleTap(map[i].from)) ?? hits[0];
  }
  return -1;
}

function show(index) {
  const row = document.querySelector(`.row[data-row="${index}"]`);
  if (!row) return;
  document.querySelector(".row.hit")?.classList.remove("hit");
  row.classList.add("hit");
  row.scrollIntoView({ block: "center" });
  clearTimeout(hitTimer);
  hitTimer = setTimeout(() => document.querySelector(".row.hit")?.classList.remove("hit"), HIT_MS);
}

/** Jumps to the remap of the first of these keys that this profile has, on either layer. */
function jump(keys) {
  const tab = state.layerTab;
  for (const layer of [tab, 3 - tab]) {
    state.layerTab = layer;
    for (const key of keys) {
      const index = find(currentMap(), key);
      if (index < 0) continue;
      if (layer !== tab) render();
      show(index);
      return true;
    }
  }
  state.layerTab = tab;
  return false;
}

function offer(key, text) {
  const close = () => document.querySelector(".find-banner")?.remove();
  document.querySelector(".profile-head")?.append(el("div", { class: "find-banner", role: "status" },
    el("span", {}, text),
    el("button", { class: "btn primary", type: "button", onclick: () => { close(); addMapping(currentMap(), canonicalTrigger([...key.mods, key.name].join("+"))); } }, "Add remap"),
    el("button", { class: "icon-btn", type: "button", "aria-label": "Dismiss", html: ICONS.x, onclick: close })));
}

function press(keys, text) {
  document.querySelector(".find-banner")?.remove();
  if (jump(keys)) return;
  const name = keys.findLast((key) => OFFERED.test(key) || MOUSE_LABELS[key]);
  if (name) offer({ name, mods: held }, [...held, ""].join("+") + text(name));
}

/** A button of a mouse that only the host sees. It stands for the key its device profile sends, unless the button is remapped itself. */
export function findButton(name) {
  if (busy() || !MOUSE_LABELS[name] || name.startsWith("ThumbWheel")) return;
  const button = (state.config.devices ?? []).filter((d) => d.enabled).flatMap((d) => d.buttons).find((b) => b.trigger === name);
  const action = button && (button.action ?? button.default);
  press(action?.type === "tap" ? [name, action.value] : [name],
    (key) => (key === name ? `${MOUSE_LABELS[name]} isn't remapped here.` : `${name} sends ${key}, which isn't remapped here.`));
}

const holdMods = (e) => { held = MODS.filter((_, i) => [e.ctrlKey, e.shiftKey, e.altKey, e.metaKey][i]); };

/** Only looks: the key or click still does what it normally does on the page. */
export function startFind() {
  addEventListener("blur", () => { held = []; });
  document.addEventListener("keyup", holdMods);
  document.addEventListener("keydown", (e) => {
    holdMods(e);
    if (e.repeat || PAGE_KEYS.has(e.code) || MODIFIER_CODES[e.code] || busy()) return;
    const key = keyName(e.code);
    if (key) press([key], (name) => `${name} isn't remapped here.`);
  });
  document.addEventListener("mousedown", (e) => {
    holdMods(e);
    const name = { 1: "MButton", 3: "XButton1", 4: "XButton2" }[e.button];
    if (name && !busy()) press([name], () => `${MOUSE_LABELS[name]} isn't remapped here.`);
  });
}
