import { scheduleSave } from "../bridge.js";
import { el } from "../dom.js";
import { MAX_ARGS, MAX_PATH, MAX_TEXT, MAX_WHEEL } from "../keys.js";
import { render } from "../render.js";

const KIND = "appkeys-actions";
const TYPES = new Set(["tap", "down", "up", "text", "delay", "click", "wheel", "app", "haptic", "widget", "ring", "layer", "dpi"]);
const LIMITS = { text: MAX_TEXT, app: MAX_PATH };
const glyph = (code) => el("span", { class: "lucide", "aria-hidden": "true" }, String.fromCharCode(code));

/** Keeps only known block fields so a pasted file cannot inject anything else. */
function clean(a) {
  if (!a || typeof a !== "object" || !TYPES.has(a.type)) return null;
  const value = typeof a.value === "string" ? a.value.slice(0, LIMITS[a.type] ?? 200) : "";
  const block = { type: a.type, value };
  if (Number.isFinite(a.delay)) block.delay = Math.max(0, Math.min(60000, Math.round(a.delay)));
  if (Number.isFinite(a.amount)) block.amount = Math.max(1, Math.min(MAX_WHEEL, Math.round(a.amount)));
  if (typeof a.args === "string") block.args = a.args.slice(0, MAX_ARGS);
  return block;
}

/** The blocks on a clipboard text, or null when it is not an AppKeys action list. */
export function parseActions(text) {
  try {
    const data = JSON.parse(text);
    if (data?.kind !== KIND || !Array.isArray(data.actions)) return null;
    const blocks = data.actions.map(clean);
    return blocks.length && blocks.every(Boolean) ? blocks : null;
  } catch {
    return null;
  }
}

/** Why the blocks cannot be added to this macro, or "" when they can. A ring block is the whole macro and a ring slot cannot hold one. */
export function pasteBlocker(macro, blocks, slot) {
  if (macro.actions.some((a) => a.type === "ring")) return "This mapping is a Show Action Ring block and takes no more blocks.";
  if (blocks.some((b) => b.type === "ring") && macro.actions.some((a) => a.type !== "indicator")) return "Show Action Ring must be the only block in a mapping.";
  if (slot && blocks.some((b) => b.type === "ring")) return "A ring slot cannot hold a Show Action Ring block.";
  if (slot && blocks.some((b) => b.type === "layer")) return "A ring slot cannot hold a Switch Layer block.";
  if (slot && blocks.some((b) => b.type === "dpi")) return "A ring slot cannot hold a Mouse Speed block.";
  return "";
}

/** Copy and Paste icon buttons for one macro's action list. */
export function clipButtons(macro, slot) {
  const copy = el("button", { class: "icon-chip", type: "button", title: "Copy these actions", "aria-label": "Copy actions" }, glyph(57502));
  const paste = el("button", { class: "icon-chip", type: "button", title: "Paste copied actions", "aria-label": "Paste actions" }, glyph(58344));
  const real = macro.actions.filter((a) => a.type !== "indicator");
  copy.disabled = real.length === 0;

  copy.addEventListener("click", () => {
    navigator.clipboard.writeText(JSON.stringify({ kind: KIND, version: 1, actions: real })).then(() => {
      render();
      const status = document.getElementById("status");
      if (status) status.textContent = "Actions copied";
    });
  });

  // null when the clipboard holds no AppKeys actions, undefined when it cannot be read at all.
  const read = () => navigator.clipboard.readText().then(parseActions, () => undefined);
  // Greyed out when the clipboard holds no AppKeys actions or this macro cannot take them. An unreadable clipboard leaves it enabled.
  read().then((blocks) => {
    if (blocks === undefined) return;
    if (blocks === null) { paste.disabled = true; paste.title = "The clipboard holds no copied actions"; return; }
    const why = pasteBlocker(macro, blocks, slot);
    paste.disabled = Boolean(why);
    if (why) paste.title = why;
  });

  paste.addEventListener("click", async () => {
    const blocks = await read();
    if (!blocks || pasteBlocker(macro, blocks, slot)) return;
    macro.actions.push(...blocks);
    scheduleSave();
    render();
  });
  return [copy, paste];
}
