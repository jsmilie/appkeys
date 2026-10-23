import { el } from "./dom.js";
import { MODIFIER_CODES, keyName } from "./keys.js";

export function startCapture(button, kind, onDone, onCancel) {
  button.className = "capture capturing";
  button.replaceChildren(el("span", {}, kind === "trigger" ? "Press a key or mouse button…" : "Press a key or combo…"));

  let pendingModifier = null;
  const stop = () => {
    removeEventListener("keydown", onKeyDown, true);
    removeEventListener("keyup", onKeyUp, true);
    removeEventListener("mousedown", onMouseDown, true);
    removeEventListener("blur", cancel);
  };
  const done = (value) => { stop(); onDone(value); };
  const cancel = () => { stop(); onCancel(); };

  function onKeyDown(e) {
    e.preventDefault();
    e.stopPropagation();
    if (e.repeat) return;

    const modifier = MODIFIER_CODES[e.code];
    if (modifier) {
      if (kind === "trigger") return done(modifier[0]);
      pendingModifier = modifier[1];
      return;
    }
    const name = keyName(e.code);
    if (!name) return;
    if (kind === "trigger") return done(name);

    const mods = [];
    if (e.ctrlKey) mods.push("Ctrl");
    if (e.shiftKey) mods.push("Shift");
    if (e.altKey) mods.push("Alt");
    if (e.metaKey) mods.push("Win");
    done([...mods, name].join("+"));
  }

  function onKeyUp(e) {
    e.preventDefault();
    // A modifier pressed and released alone is the output itself.
    if (kind === "output" && pendingModifier && MODIFIER_CODES[e.code]) done(pendingModifier);
  }

  function onMouseDown(e) {
    if (e.button === 0) return cancel();
    e.preventDefault();
    if (kind !== "trigger") return;
    const token = { 1: "MButton", 3: "XButton1", 4: "XButton2" }[e.button];
    if (token) done(token);
  }

  addEventListener("keydown", onKeyDown, true);
  addEventListener("keyup", onKeyUp, true);
  addEventListener("mousedown", onMouseDown, true);
  addEventListener("blur", cancel);
}
