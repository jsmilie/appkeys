import { el } from "./dom.js";
import { MODIFIER_CODES, canonicalTrigger, keyName } from "./keys.js";

export function startCapture(button, kind, onDone, onCancel, onMouse) {
  button.className = "capture capturing";
  button.replaceChildren(el("span", {}, kind === "trigger" ? "Hold modifiers, press a key, mouse button or scroll…" : onMouse ? "Key, click or scroll (Esc cancels)" : "Press a key (Esc cancels)"));

  let pendingModifier = null;
  let lastModifier = null;
  const stop = () => {
    removeEventListener("keydown", onKeyDown, true);
    removeEventListener("keyup", onKeyUp, true);
    removeEventListener("mousedown", onMouseDown, true);
    removeEventListener("wheel", onWheel, true);
    removeEventListener("contextmenu", noMenu, true);
    removeEventListener("blur", cancel);
  };
  const done = (value) => { stop(); onDone(kind === "trigger" ? canonicalTrigger(value) : value); };
  const cancel = () => { stop(); onCancel(); };
  const noMenu = (e) => e.preventDefault();

  const heldMods = (e, exclude = "") => {
    const mods = [];
    if (e.ctrlKey && exclude !== "Ctrl") mods.push("Ctrl");
    if (e.shiftKey && exclude !== "Shift") mods.push("Shift");
    if (e.altKey && exclude !== "Alt") mods.push("Alt");
    if (e.metaKey && exclude !== "Win") mods.push("Win");
    return mods;
  };

  function onKeyDown(e) {
    e.preventDefault();
    e.stopPropagation();
    if (e.repeat) return;
    if (kind === "output" && e.code === "Escape") return cancel();

    const modifier = MODIFIER_CODES[e.code];
    if (modifier) {
      if (kind === "trigger") lastModifier = [...heldMods(e, modifier[1]), modifier[0]].join("+");
      else pendingModifier = modifier[1];
      return;
    }
    const name = keyName(e.code);
    if (!name) return;
    done([...heldMods(e), name].join("+"));
  }

  function onKeyUp(e) {
    e.preventDefault();
    if (!MODIFIER_CODES[e.code]) return;
    // A modifier pressed and released alone is the trigger or output itself.
    if (kind === "output" && pendingModifier) done(pendingModifier);
    if (kind === "trigger" && lastModifier) done(lastModifier);
  }

  function onMouseDown(e) {
    if (e.button === 0) return cancel();
    e.preventDefault();
    if (kind === "output") {
      const button = { 1: "MButton", 2: "Right", 3: "XButton1", 4: "XButton2" }[e.button];
      if (onMouse && button) { stop(); onMouse({ type: "click", value: button }); }
      return;
    }
    const token = { 1: "MButton", 3: "XButton1", 4: "XButton2" }[e.button];
    if (token) done([...heldMods(e), token].join("+"));
  }

  function onWheel(e) {
    e.preventDefault();
    if (kind === "output" && !onMouse) return;
    const horizontal = Math.abs(e.deltaX) > Math.abs(e.deltaY);
    const delta = horizontal ? e.deltaX : e.deltaY;
    if (delta === 0) return;
    const direction = horizontal ? (delta > 0 ? "right" : "left") : (delta > 0 ? "down" : "up");
    if (kind === "trigger") return done([...heldMods(e), "Wheel" + direction[0].toUpperCase() + direction.slice(1)].join("+"));
    stop();
    onMouse({ type: "wheel", value: direction });
  }

  addEventListener("keydown", onKeyDown, true);
  addEventListener("keyup", onKeyUp, true);
  addEventListener("mousedown", onMouseDown, true);
  addEventListener("wheel", onWheel, { capture: true, passive: false });
  addEventListener("contextmenu", noMenu, true);
  addEventListener("blur", cancel);
}
