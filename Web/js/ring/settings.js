import { scheduleSave, send } from "../bridge.js";
import { hapticControls } from "../cards/hapticblock.js";
import { el } from "../dom.js";
import { DEFAULT_HAPTIC_LEVEL } from "../keys.js";
import { LAYOUTS, STYLES, circlePoints } from "./layout.js";

const TABS = [["look", "Look"], ["feel", "Feel"]];
let activeTab = "look";

/** Ring settings dialog: Look (style, shape, animation) and Feel (hover haptic). Values are global; profile tabs see them read-only. */
export function openRingSettings(ring, global, onLook) {
  const close = () => { scrim.remove(); document.removeEventListener("keydown", onKey); document.querySelector("[data-ring-settings]")?.focus(); };
  const onKey = (e) => { if (e.key === "Escape") close(); };

  const tabs = el("div", { class: "tabs", role: "tablist" });
  const body = el("div", { class: "modal-body ring-settings" });
  const show = (id) => {
    activeTab = id;
    tabs.replaceChildren(...TABS.map(([tab, name]) => el("button", {
      class: "tab" + (tab === id ? " on" : ""), role: "tab", "aria-selected": String(tab === id), onclick: () => show(tab),
    }, name)));
    body.replaceChildren(...(id === "look" ? lookTab(ring, global, onLook) : feelTab(ring, global)));
  };

  const scrim = el("div", { class: "modal-scrim", onclick: (e) => { if (e.target === scrim) close(); } },
    el("div", { class: "modal", role: "dialog", "aria-modal": "true", "aria-label": "Ring settings" },
      el("div", { class: "modal-head" }, el("div", { class: "modal-title" }, "Ring settings"), tabs),
      body,
      el("div", { class: "modal-foot" }, el("button", { class: "btn", onclick: close }, "Close"))));
  document.addEventListener("keydown", onKey);
  document.body.append(scrim);
  show(activeTab);
  scrim.querySelector(".tab.on").focus();
}

const note = (global) => global ? [] : [el("p", { class: "note" }, "These settings come from Global. Switch the profile to Global to change them.")];
const lockAttr = (global) => global ? {} : { disabled: "" };

/** A group of buttons where one is pressed; pressing updates the group in place so focus stays put. */
function choiceGroup(label, options, current, global, pick, makeButton) {
  const buttons = options.map(([id, name]) => {
    const button = makeButton(id, name);
    button.dataset.id = id;
    button.classList.toggle("on", id === current);
    button.setAttribute("aria-pressed", String(id === current));
    if (!global) button.disabled = true;
    button.addEventListener("click", () => {
      pick(id);
      buttons.forEach((b) => { const on = b.dataset.id === id; b.classList.toggle("on", on); b.setAttribute("aria-pressed", String(on)); });
    });
    return button;
  });
  return el("div", { class: "choice-group", role: "group", "aria-label": label }, ...buttons);
}

function swatch(id, name) {
  return el("button", { class: "style-swatch", "data-style": id, title: name },
    el("span", { class: "swatch-nodes" }, el("span", { class: "swatch-dot" }), el("span", { class: "swatch-dot hot" })),
    el("span", { class: "swatch-name" }, name));
}

function lookTab(ring, global, onLook) {
  const style = choiceGroup("Style", STYLES, ring.style, global, (id) => { ring.style = id; scheduleSave(); onLook(); }, swatch);
  const shape = choiceGroup("Shape", LAYOUTS, ring.layout, global, (id) => {
    ring.layout = id;
    if (id === "free" && ring.points.length < circlePoints().length) ring.points = circlePoints();
    scheduleSave();
    onLook();
  }, (id, name) => el("button", { class: "btn" }, name));

  return [
    ...note(global),
    el("div", { class: "field" }, el("span", { class: "lbl" }, "Style"), style),
    el("div", { class: "field" }, el("span", { class: "lbl" }, "Shape"), shape),
    switchRow("Animate", ring.motion, global, (on) => { ring.motion = on; scheduleSave(); })];
}

function feelTab(ring, global) {
  const [waveform] = hapticControls(ring, { wave: "hapticWave", level: "hapticLevel" }, scheduleSave, !global);
  const level = ring.hapticLevel ?? DEFAULT_HAPTIC_LEVEL;
  const readout = el("span", { class: "range-value" }, String(level));
  const slider = el("input", { class: "range", type: "range", min: "0", max: "100", step: "5", value: String(level), "aria-label": "Haptic intensity", ...lockAttr(global) });
  slider.addEventListener("input", () => {
    ring.hapticLevel = Number(slider.value);
    readout.textContent = slider.value;
    scheduleSave();
  });
  const tryIt = el("button", { class: "btn", onclick: () => send({ type: "haptic", waveform: ring.hapticWave, level: ring.hapticLevel ?? DEFAULT_HAPTIC_LEVEL }) }, "Try");

  return [
    ...note(global),
    switchRow("Pulse when hovering an item", ring.haptics, global, (on) => { ring.haptics = on; scheduleSave(); }),
    el("div", { class: "field-row" }, el("span", {}, "Waveform"), waveform),
    el("label", { class: "field-row" }, el("span", {}, "Intensity"), el("span", { class: "range-wrap" }, slider, readout)),
    el("div", { class: "field-row" }, el("span", { class: "note" }, "Plays on the MX Master 4"), tryIt)];
}

function switchRow(label, on, global, set) {
  const input = el("input", { class: "switch", type: "checkbox", role: "switch", ...(on ? { checked: "" } : {}), ...lockAttr(global) });
  input.addEventListener("change", () => set(input.checked));
  return el("label", { class: "field-row" }, el("span", {}, label), input);
}
