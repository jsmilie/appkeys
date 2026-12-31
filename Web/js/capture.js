import { el } from "./dom.js";
import { bridge, send } from "./bridge.js";
import { MODIFIER_CODES, MOUSE_LABELS, canonicalTrigger, keyName } from "./keys.js";
import { deviceAction } from "./state.js";

const SHARED_KEY = /^((Ctrl|Shift|Alt|Win)\+)*F(1[3-9]|2[0-4])$/;

/** A button that sends a shared key stands for that key. Any other key it sends is also on the keyboard, so then only the button is meant. */
function triggerOf(name) {
  const action = deviceAction(name);
  return action?.type === "tap" && SHARED_KEY.test(action.value) ? action.value : name;
}

export function startCapture(button, kind, onDone, onCancel, onMouse) {
  button.className = "capture capturing";
  button.replaceChildren(el("span", {}, kind === "trigger" ? "Hold modifiers, press a key, mouse button or scroll…" : onMouse ? "Key, click or scroll (left click cancels)" : "Press a key (left click cancels)"));

  let pendingModifier = null;
  let lastModifier = null;
  let liveMods = [];
  const stop = () => {
    removeEventListener("keydown", onKeyDown, true);
    removeEventListener("keyup", onKeyUp, true);
    removeEventListener("mousedown", onMouseDown, true);
    removeEventListener("wheel", onWheel, true);
    removeEventListener("contextmenu", noMenu, true);
    removeEventListener("blur", cancel);
    bridge?.removeEventListener("message", onHostMessage);
    send({ type: "captureKeys", on: false });
  };
  const done = (value) => { stop(); onDone(kind === "trigger" ? canonicalTrigger(value) : value); };
  const cancel = () => { stop(); onCancel(); };
  const noMenu = (e) => e.preventDefault();

  // The page never receives browser and media keys, so the host reports them. The host also swallows the Win keys
  // (so Start never opens) and reports them as winKey; they are replayed through the same modifier logic.
  let winHeld = false;
  const onHostMessage = (e) => {
    if (e.data.type === "mediaKey") {
      // Media keys cannot be triggers, but mouse buttons that only the host can see arrive the same way and can.
      if (kind !== "trigger") done(e.data.name);
      else if (MOUSE_LABELS[e.data.name]) done([...new Set([...liveMods, ...triggerOf(e.data.name).split("+")])].join("+"));
    }
    if (e.data.type === "winKey") {
      winHeld = e.data.down;
      const synthetic = {
        code: e.data.code, repeat: false, ctrlKey: liveMods.includes("Ctrl"), shiftKey: liveMods.includes("Shift"),
        altKey: liveMods.includes("Alt"), metaKey: false, preventDefault() {}, stopPropagation() {},
      };
      if (e.data.down) onKeyDown(synthetic); else onKeyUp(synthetic);
    }
  };

  const heldMods = (e, exclude = "") => {
    const mods = [];
    if (e.ctrlKey && exclude !== "Ctrl") mods.push("Ctrl");
    if (e.shiftKey && exclude !== "Shift") mods.push("Shift");
    if (e.altKey && exclude !== "Alt") mods.push("Alt");
    if ((e.metaKey || winHeld) && exclude !== "Win") mods.push("Win");
    return mods;
  };

  function onKeyDown(e) {
    e.preventDefault();
    e.stopPropagation();
    liveMods = heldMods(e);
    if (e.repeat) return;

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
    liveMods = heldMods(e);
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
  bridge?.addEventListener("message", onHostMessage);
  send({ type: "captureKeys", on: true });
}
