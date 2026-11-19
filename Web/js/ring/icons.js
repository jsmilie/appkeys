import { send } from "../bridge.js";
import { el } from "../dom.js";
import { state } from "../state.js";
import { widgetIcon } from "./widgets.js";

let names = null;
let tags = {};
let loading = false;

/** Loads the Lucide name to codepoint map once, then calls `done` so glyphs can draw. Keywords load alongside and are optional. */
export function loadLucide(done) {
  if (names || loading) return;
  loading = true;
  fetch("fonts/lucide-tags.json").then((r) => r.json()).then((t) => { tags = t; }).catch(() => {});
  fetch("fonts/lucide.json")
    .then((r) => r.json())
    .then((map) => { names = map; done(); })
    .catch(() => { names = {}; });
}

export const lucideNames = () => (names ? Object.keys(names) : []);
export const glyphOf = (name) => (names && names[name] != null ? String.fromCodePoint(names[name]) : "");

const pendingPaths = new Set();

/** Asks the host for an exe icon the first time a slot uses it. */
export function ensureExeIcon(path) {
  if (!path || path in state.icons || pendingPaths.has(path)) return;
  pendingPaths.add(path);
  send({ type: "getIcons", paths: [path] });
}

/** Content for a node or button: exe icon image, Lucide glyph, or the first letter of the label. */
export function iconContent(slot) {
  const icon = slot.widget ? widgetIcon(slot) : slot.icon ?? "";
  if (icon.startsWith("exe:") || icon === "app") {
    const path = icon === "app" ? icon : icon.slice(4);
    ensureExeIcon(path);
    const url = state.icons[path];
    if (url) return el("img", { class: "slot-img", src: url, alt: "", draggable: "false" });
  } else {
    const glyph = glyphOf(icon);
    if (glyph) return el("span", { class: "lucide", "aria-hidden": "true" }, glyph);
  }
  return el("span", { class: "slot-letter" }, (slot.label || "?").trim().charAt(0).toUpperCase() || "?");
}

/** Inline picker: search box and a grid of Lucide icons. */
export function iconPicker(current, pick) {
  const grid = el("div", { class: "icon-grid", role: "listbox", "aria-label": "Icons" });
  const search = el("input", { class: "chip-input", type: "search", placeholder: "Search icons", "aria-label": "Search icons", spellcheck: "false" });
  const fill = () => {
    const q = search.value.trim().toLowerCase();
    const matches = lucideNames().filter((n) => !q || n.includes(q) || (tags[n] ?? "").includes(q)).slice(0, 120);
    grid.replaceChildren(...matches.map((n) =>
      el("button", { class: "icon-cell" + (n === current ? " on" : ""), title: n, "aria-label": n, onclick: () => pick(n) },
        el("span", { class: "lucide" }, glyphOf(n)))));
    if (!matches.length) grid.append(el("p", { class: "note" }, names ? "No icons match." : "Icons did not load."));
  };
  search.addEventListener("input", fill);
  fill();
  return el("div", { class: "icon-picker" }, search, grid);
}
