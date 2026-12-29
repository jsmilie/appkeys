import { scheduleSave } from "../bridge.js";
import { el } from "../dom.js";
import { state } from "../state.js";

// Keep in sync with PadConfig and PadOptions.
const DEFAULTS = { enabled: true, brightness: 40, timeoutSeconds: 120 };
const OPTION_DEFAULTS = { showKey: true, showAction: false, showProfile: true, alerts: true, animation: "ripple", idle: "status", cycle1: "status", cycle2: "clock", cycle3: "critter", cycleSeconds: 10 };
const TIMEOUTS = [[30, "30 seconds"], [60, "1 minute"], [120, "2 minutes"], [300, "5 minutes"], [600, "10 minutes"], [0, "Never"]];
const ANIMATIONS = [["none", "None"], ["ripple", "Ripple"], ["burst", "Burst"], ["slide", "Slide"], ["sparkle", "Sparkle"], ["critter", "Critter hop"], ["random", "Random"]];
const SCREENS = [["status", "Profile and layer"], ["keys", "Key labels"], ["clock", "Clock"], ["battery", "Mouse battery"], ["critter", "Critter"]];
const IDLE = [...SCREENS, ["cycle", "Cycle three screens"], ["blank", "Blank"]];
const CYCLE_TIMES = [[5, "5 seconds"], [10, "10 seconds"], [15, "15 seconds"], [30, "30 seconds"], [60, "1 minute"]];

// A saved time that is not in the list (edited by hand) still has to show up as the current choice.
const withCurrent = (times, value) => (times.some(([v]) => v === value) ? times : [...times, [value, `${value} seconds`]]);

const pad = () => (state.config.pad = { ...DEFAULTS, ...state.config.pad, options: { ...OPTION_DEFAULTS, ...state.config.pad?.options } });

function statusText() {
  const name = state.pad.name || "A pad";
  switch (state.pad.state) {
    case "connected": return `${name} is connected.`;
    case "paused": return "Paused while Vial is open.";
    case "firmware": return `${name} is plugged in, but its firmware has no screen support yet.`;
    case "missing": return "No pad found.";
    default: return "Turned off.";
  }
}

export function receivePad(message) {
  state.pad = { state: message.state, name: message.name };
  const status = document.getElementById("pad-status");
  if (status) status.textContent = statusText();
}

function checkbox(id, label, checked, change) {
  const box = el("input", { type: "checkbox", id });
  box.checked = checked;
  box.addEventListener("change", () => { change(box.checked); scheduleSave(); });
  return el("label", { class: "check-row", for: id }, box, label);
}

function dropdown(id, label, choices, value, change) {
  const select = el("select", { class: "process-select", id }, ...choices.map(([v, text]) => el("option", { value: String(v) }, text)));
  select.value = String(value);
  select.addEventListener("change", () => { change(select.value); scheduleSave(); });
  return el("label", { class: "check-row", for: id }, el("span", { class: "pad-label" }, label), select);
}

function optionRows(options, rerender) {
  return [
    checkbox("pad-key", "Show pressed pad keys, dial turns and volume", options.showKey, (on) => { options.showKey = on; rerender(); }),
    options.showKey ? checkbox("pad-action", "Show what the key does below it", options.showAction, (on) => { options.showAction = on; }) : null,
    checkbox("pad-profile", "Show the profile name when it changes", options.showProfile, (on) => { options.showProfile = on; }),
    checkbox("pad-alerts", "Show microphone and running macro alerts", options.alerts, (on) => { options.alerts = on; }),
    dropdown("pad-animation", "Key animation", ANIMATIONS, options.animation, (v) => { options.animation = v; }),
    dropdown("pad-idle", "Idle screen", IDLE, options.idle, (v) => { options.idle = v; rerender(); }),
    ...(options.idle === "cycle" ? cycleRows(options) : []),
  ];
}

function cycleRows(options) {
  return [
    dropdown("pad-cycle1", "First screen", SCREENS, options.cycle1, (v) => { options.cycle1 = v; }),
    dropdown("pad-cycle2", "Second screen", SCREENS, options.cycle2, (v) => { options.cycle2 = v; }),
    dropdown("pad-cycle3", "Third screen", SCREENS, options.cycle3, (v) => { options.cycle3 = v; }),
    dropdown("pad-cycle-time", "Switch every", withCurrent(CYCLE_TIMES, options.cycleSeconds), options.cycleSeconds, (v) => { options.cycleSeconds = Number(v); }),
  ];
}

function brightnessRow(config) {
  const readout = el("span", { class: "range-value" }, `${config.brightness}%`);
  const slider = el("input", { type: "range", class: "range", id: "pad-brightness", min: "5", max: "100", step: "5" });
  slider.value = String(config.brightness);
  slider.addEventListener("input", () => {
    config.brightness = Number(slider.value);
    readout.textContent = `${config.brightness}%`;
    scheduleSave();
  });
  return el("label", { class: "check-row", for: "pad-brightness" }, el("span", { class: "pad-label" }, "Brightness"), slider, readout);
}

/** Settings card with everything about the pad's screen; it applies to every profile. */
export function padCard(rerender) {
  const config = pad();
  // Redrawing the page drops focus, so it is put back on the control that was used.
  const redraw = () => {
    const id = document.activeElement?.id;
    rerender();
    if (id) document.getElementById(id)?.focus({ preventScroll: true });
  };
  return el("section", { class: "card pad-card" },
    el("div", { class: "card-head" }, el("div", { class: "card-title" }, "Macro pad screen")),
    el("p", { class: "test-note", id: "pad-status", role: "status" }, statusText()),
    checkbox("pad-enabled", "Show AppKeys on the pad's screen", config.enabled, (on) => { config.enabled = on; redraw(); }),
    ...(config.enabled ? [
      ...optionRows(config.options, redraw),
      brightnessRow(config),
      dropdown("pad-timeout", "Turn off after", withCurrent(TIMEOUTS, config.timeoutSeconds), config.timeoutSeconds, (v) => { config.timeoutSeconds = Number(v); redraw(); }),
      config.timeoutSeconds === 0
        ? el("p", { class: "test-note" }, "A screen that never turns off wears out faster and can keep a faint image of what it showed.")
        : null,
    ] : []));
}
