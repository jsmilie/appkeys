import { bridge, send } from "../bridge.js";
import { el } from "../dom.js";
import { state } from "../state.js";

const WIDTH = 128, HEIGHT = 32, SCALE = 4, DOT = 3.4;
// The dimmest setting is still readable on the pad, so it has to be here too.
const DIMMEST = 0.35;
const OFF_NOTE_MS = 4000;

// What each event is called, what the caption says, which options let the pad show it, and how long it lasts (see PadState and PadDemo).
const EVENTS = {
  key: ["Key press", "A key press", (o) => o.showKey || !["none", "slide"].includes(o.animation), 1200],
  volume: ["Volume dial", "Turning the volume up", (o) => o.showKey, 2550],
  profile: ["Profile change", "Switching to an app with another profile", (o) => o.showProfile, 2500],
  mic: ["Mic off", "Muting the microphone", (o) => o.alerts, 1800],
  macro: ["Macro running", "A repeating macro waiting for its next round", (o) => o.alerts, 4000],
};

let image = null;
let caption = "";
let captionTimer = 0;

const options = () => state.config.pad.options;
const idleText = () => (options().idle === "blank" ? "Idle screen: blank, so the screen is off" : "Idle screen");

function setCaption(text) {
  caption = text;
  const node = document.getElementById("pad-demo-text");
  if (node) node.textContent = text;
}

/** Plays an event on the simulated screen: a key of EVENTS, or "idle". */
export function playDemo(what) {
  const event = EVENTS[what];
  const shown = event?.[2](options());
  setCaption(!event ? idleText() : shown ? event[1] : "Turned off, so the pad keeps showing its idle screen");
  clearTimeout(captionTimer);
  if (event) captionTimer = setTimeout(() => setCaption(idleText()), shown ? event[3] : OFF_NOTE_MS);
  send({ type: "padDemo", on: true, config: state.config.pad, play: shown ? what : "idle" });
}

/** Repaints with the current brightness. */
export function paintDemo() {
  const canvas = document.getElementById("pad-demo");
  if (!canvas || !image) return;
  const context = canvas.getContext("2d");
  context.clearRect(0, 0, canvas.width, canvas.height);
  context.fillStyle = getComputedStyle(canvas).color;
  context.globalAlpha = DIMMEST + (1 - DIMMEST) * state.config.pad.brightness / 100;
  // SSD1306 order: each byte is eight pixels of a column, lowest bit on top.
  for (let y = 0; y < HEIGHT; y++)
    for (let x = 0; x < WIDTH; x++)
      if (image[(y >> 3) * WIDTH + x] >> (y & 7) & 1) context.fillRect(x * SCALE, y * SCALE, DOT, DOT);
}

export function receiveDemoFrame(message) {
  if (!document.getElementById("pad-demo")) {
    image = null;
    caption = "";
    send({ type: "padDemo", on: false });
    return;
  }
  image = Uint8Array.from(atob(message.image), (c) => c.charCodeAt(0));
  paintDemo();
}

/** The simulated screen with its buttons. The host draws it, so the design preview in a plain browser has none. */
export function padDemo() {
  if (!bridge) return null;
  send({ type: "padDemo", on: true, config: state.config.pad });
  requestAnimationFrame(paintDemo);
  return el("div", { class: "pad-demo", role: "group", "aria-label": "Preview of the pad's screen" },
    el("canvas", { id: "pad-demo", width: String(WIDTH * SCALE), height: String(HEIGHT * SCALE), role: "img", "aria-label": "Simulated pad screen", "aria-describedby": "pad-demo-text" }),
    el("div", { class: "card-hint", id: "pad-demo-text", role: "status" }, caption || idleText()),
    el("div", { class: "test-actions" },
      ...Object.entries(EVENTS).map(([what, [label]]) => el("button", { class: "btn", type: "button", id: `pad-demo-${what}`, onclick: () => playDemo(what) }, label))));
}
