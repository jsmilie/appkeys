import { scheduleSave, send } from "../bridge.js";
import { hapticControls } from "../cards/hapticblock.js";
import { el } from "../dom.js";
import { DEFAULT_HAPTIC_LEVEL } from "../keys.js";
import { LAYOUTS, circlePoints } from "./layout.js";
import { choiceGroup, customLook, lockAttr, styleField, switchRow } from "./look.js";

const TABS = [["look", "Look"], ["feel", "Feel"]];
let activeTab = "look";

/** The Ring settings head (title and tabs) and body, shared by the dialog and the ring look window. `ctx` has save (after an edit), onLook (redraw the stage) and send (to the host). Values are global; profile tabs see them read-only. */
export function ringSettingsPanel(ring, global, ctx) {
  const tabs = el("div", { class: "tabs", role: "tablist" });
  const body = el("div", { class: "modal-body ring-settings" });
  const show = (id) => {
    activeTab = id;
    tabs.replaceChildren(...TABS.map(([tab, name]) => el("button", {
      class: "tab" + (tab === id ? " on" : ""), role: "tab", "aria-selected": String(tab === id), onclick: () => show(tab),
    }, name)));
    body.replaceChildren(...(id === "look" ? lookTab(ring, global, ctx, () => show("look")) : feelTab(ring, global, ctx)));
  };
  show(activeTab);
  return { head: el("div", { class: "modal-head" }, el("div", { class: "modal-title" }, "Ring settings"), tabs), body, tabs };
}

export function openRingSettings(ring, global, onLook) {
  const close = () => { scrim.remove(); document.removeEventListener("keydown", onKey); document.querySelector("[data-ring-settings]")?.focus(); };
  const onKey = (e) => { if (e.key === "Escape") close(); };
  const { head, body, tabs } = ringSettingsPanel(ring, global, { save: scheduleSave, onLook, send });

  const scrim = el("div", { class: "modal-scrim", onclick: (e) => { if (e.target === scrim) close(); } },
    el("div", { class: "modal", role: "dialog", "aria-modal": "true", "aria-label": "Ring settings" },
      head,
      body,
      el("div", { class: "modal-foot" }, el("button", { class: "btn", onclick: close }, "Close"))));
  document.addEventListener("keydown", onKey);
  document.body.append(scrim);
  tabs.querySelector(".tab.on").focus();
}
const note = (global) => global ? [] : [el("p", { class: "note" }, "These settings come from Global. Switch the profile to Global to change them.")];
function lookTab(ring, global, ctx, refreshDialog) {
  const changed = () => { ctx.save(); ctx.onLook(); };
  const shape = choiceGroup("Shape", LAYOUTS, ring.layout, global, (id) => {
    ring.layout = id;
    if (id === "free" && ring.points.length < circlePoints().length) ring.points = circlePoints();
    changed();
  }, (id, name) => el("button", { class: "btn" }, name));

  return [
    ...note(global),
    styleField(ring, global, changed, refreshDialog),
    ring.style === "custom" ? customLook(ring, global, changed, refreshDialog) : null,
    el("div", { class: "field" }, el("span", { class: "lbl" }, "Shape"), shape),
    switchRow("Compact ring", ring.compact, global, (on) => { ring.compact = on; changed(); }),
    switchRow("Animate", ring.motion, global, (on) => { ring.motion = on; ctx.save(); })].filter(Boolean);
}

function feelTab(ring, global, ctx) {
  const [waveform] = hapticControls(ring, { wave: "hapticWave", level: "hapticLevel" }, ctx.save, !global);
  const level = ring.hapticLevel ?? DEFAULT_HAPTIC_LEVEL;
  const readout = el("span", { class: "range-value" }, String(level));
  const slider = el("input", { class: "range", type: "range", min: "0", max: "100", step: "5", value: String(level), "aria-label": "Haptic intensity", ...lockAttr(global) });
  slider.addEventListener("input", () => {
    ring.hapticLevel = Number(slider.value);
    readout.textContent = slider.value;
    ctx.save();
  });
  const tryIt = el("button", { class: "btn", onclick: () => ctx.send({ type: "haptic", waveform: ring.hapticWave, level: ring.hapticLevel ?? DEFAULT_HAPTIC_LEVEL }) }, "Try");

  return [
    ...note(global),
    switchRow("Pulse when hovering an item", ring.haptics, global, (on) => { ring.haptics = on; ctx.save(); }),
    el("div", { class: "field-row" }, el("span", {}, "Waveform"), waveform),
    el("label", { class: "field-row" }, el("span", {}, "Intensity"), el("span", { class: "range-wrap" }, slider, readout)),
    el("div", { class: "field-row" }, el("span", { class: "note" }, "Plays on the MX Master 4"), tryIt)];
}
