import { bridge, send } from "../bridge.js";
import { ICONS, el } from "../dom.js";
import { state } from "../state.js";
import { MEDIA_KEYS, SHARED_ACTIONS, actionSelect, describeAction } from "./deviceactions.js";
import { padCard, padStatusText } from "./pad.js";

/** Value of state.device while the pad's page is open. */
export const PAD = "pad";
const GROUPS = [...SHARED_ACTIONS, ["Media", "tap", MEDIA_KEYS]];
const HINT = "Press a key on the pad, or click one here. Your app profiles decide what F13 to F24 do.";

let selected = 0;
let note = "";
let awaitingSave = false;
let screenOpen = false;

const ask = (action, more = {}) => send({ type: "pad", action, ...more });
const padName = () => state.pad.name || state.padLayout.layout?.name || "Macro pad";
const busy = () => document.querySelector(".capturing") || document.querySelector("select:open");

/** Positions of a layout: the push buttons of the dials are the last keys, and two turns per dial follow. */
function parts(layout) {
  const keys = layout.actions.length - 2 * layout.dials;
  return { keys, plain: keys - layout.dials };
}

function nameOf(layout, index) {
  const { plain } = parts(layout);
  if (index < plain) return `Key ${index + 1}`;
  if (layout.dials === 2) return index === plain ? "Top dial" : "Bottom dial";
  return `Dial ${index - plain + 1}`;
}

const describe = (action) => (!action ? "Set in Vial" : action.type === "none" ? "Nothing" : describeAction(action, GROUPS));

/** Card on the Devices tab. */
export function padDeviceCard(rerender) {
  return el("section", { class: "card device-card" },
    el("div", {}, el("div", { class: "card-title" }, padName()), el("div", { class: "card-hint", role: "status" }, padStatusText())),
    el("button", { class: "btn", "data-open": PAD, onclick: () => { state.device = PAD; note = ""; rerender(); document.getElementById("device-back")?.focus(); } }, "Edit device"));
}

export function padPage(rerender) {
  // Redrawing the page drops focus, so it is put back on the control that was used.
  const redraw = () => {
    const id = document.activeElement?.id;
    rerender();
    if (id) document.getElementById(id)?.focus({ preventScroll: true });
  };
  const leave = () => { state.device = null; state.deviceRevert = false; rerender(); document.querySelector(`[data-open="${PAD}"]`)?.focus(); };
  const { layout, differs } = state.padLayout;
  return [
    el("button", { class: "btn device-back", id: "device-back", onclick: leave }, el("span", { html: ICONS.back }), "Devices"),
    layout && differs ? differsCard() : null,
    el("section", { class: "card pad-card" },
      el("div", { class: "card-head" }, el("div", { class: "card-title" }, padName()), el("div", { class: "card-hint", role: "status" }, padStatusText())),
      el("p", { class: "test-note" }, "Keys are saved on the pad, so they work on any PC and when AppKeys is closed.")),
    layout ? keysCard(layout, differs, redraw) : missingCard(),
    screenCard(rerender, redraw),
    layout && !differs ? profileCard(layout, redraw) : null,
  ].filter(Boolean);
}

function differsCard() {
  return el("section", { class: "card pad-card pad-differs", role: "alert" },
    el("p", {}, "This pad has a different layout from your saved copy. Which one do you want to keep?"),
    el("div", { class: "test-actions" },
      el("button", { class: "btn primary", id: "pad-restore", onclick: () => { awaitingSave = true; ask("restore"); } }, "Restore my layout"),
      el("button", { class: "btn", id: "pad-keep", onclick: () => ask("keep") }, "Keep what is on the pad")));
}

function missingCard() {
  const text = state.pad.state === "connected" ? "This pad does not let AppKeys read its keys."
    : state.pad.state === "paused" ? "Close Vial to edit the pad's keys here."
    : "Plug in the pad to edit its keys.";
  return el("section", { class: "card pad-card" }, el("div", { class: "card-head" }, el("div", { class: "card-title" }, "Keys and dials")), el("p", { class: "test-note" }, text));
}

function keysCard(layout, differs, redraw) {
  const { keys, plain } = parts(layout);
  if (selected >= keys) selected = 0;
  const button = (index) => el("button", {
    class: "pad-key" + (index >= plain ? " dial" : "") + (index === selected ? " on" : ""), type: "button", id: `pad-key-${index}`,
    "aria-pressed": String(index === selected), "aria-label": `${nameOf(layout, index)}, sends ${describe(layout.actions[index])}`, title: describe(layout.actions[index]),
    onclick: () => { selected = index; note = ""; redraw(); },
  }, el("span", {}, describe(layout.actions[index])));
  const range = (from, to) => Array.from({ length: to - from }, (_, i) => button(from + i));
  const slots = selected < plain ? [["Sends", selected]]
    : [["Press", selected], ["Turn left", keys + 2 * (selected - plain)], ["Turn right", keys + 2 * (selected - plain) + 1]];
  return el("section", { class: "card pad-card" },
    el("div", { class: "card-head" }, el("div", { class: "card-title" }, "Keys and dials")),
    el("p", { class: "test-note", id: "pad-message", role: "status" }, note || (state.config.pad?.enabled === false ? "Click a key to change it. To find keys by pressing them, turn the pad's screen on below." : HINT)),
    el("div", { class: "pad-layout" },
      el("div", { class: "pad-picture", role: "group", "aria-label": "Keys of the pad" },
        el("div", { class: "pad-keys" }, el("div", { class: "pad-oled", "aria-hidden": "true" }), ...range(0, plain)),
        el("div", { class: "pad-dials" }, ...range(plain, keys))),
      el("div", { class: "pad-editor" },
        el("div", { class: "card-title" }, nameOf(layout, selected)),
        ...slots.map(([label, slot]) => slotRow(layout, label, slot, differs, redraw)))));
}

function slotRow(layout, label, slot, locked, redraw) {
  const id = `pad-slot-${slot}`;
  const action = layout.actions[slot];
  const apply = (next) => {
    layout.actions[slot] = next;
    awaitingSave = true;
    ask("set", { slot, value: { type: next.type, value: next.value } });
    redraw();
  };
  const first = [
    action ? null : el("option", { value: "", hidden: "" }, "Set in Vial"),
    el("option", { value: "none:" }, "Nothing"),
  ];
  const [select] = actionSelect({ id, label: `${nameOf(layout, selected)}: ${label}`, action, groups: GROUPS, first, apply, rerender: redraw });
  select.disabled = locked;
  return el("div", { class: "pad-slot" }, el("label", { class: "card-hint", for: id }, label), select);
}

function screenCard(rerender, redraw) {
  const toggle = el("button", { class: "btn", id: "pad-screen-toggle", "aria-expanded": String(screenOpen), onclick: () => { screenOpen = !screenOpen; redraw(); } }, screenOpen ? "Hide" : "Show");
  const head = el("div", { class: "device-card" },
    el("div", {}, el("div", { class: "card-title" }, "Screen"), el("div", { class: "card-hint" }, "Live preview, animation, idle screen, brightness and turn-off time")), toggle);
  return screenOpen ? padCard(rerender, head) : el("section", { class: "card pad-card" }, head);
}

function profileCard(layout, redraw) {
  const confirm = (on, focus) => { state.deviceRevert = on; redraw(); document.getElementById(focus)?.focus(); };
  const revert = () => { awaitingSave = true; ask("revert"); confirm(false, "pad-revert"); };
  return el("section", { class: "card pad-card" },
    el("div", { class: "card-head" }, el("div", { class: "card-title" }, "Device profile")),
    state.deviceRevert
      ? el("p", { role: "alert" }, `Revert the ${padName()}? Its keys and dials go back to their defaults. Your app profiles are not changed.`)
      : el("p", { class: "test-note" }, "AppKeys keeps a copy of this layout and offers to restore it on a new controller. Export it to use it on another PC."),
    el("div", { class: "test-actions" }, ...(state.deviceRevert ? [
      el("button", { class: "btn danger armed", id: "pad-revert-yes", onclick: revert }, "Revert"),
      el("button", { class: "btn", onclick: () => confirm(false, "pad-revert") }, "Cancel"),
    ] : [
      el("button", { class: "btn", onclick: () => ask("export") }, "Export…"),
      layout.hasDefault ? el("button", { class: "btn", id: "pad-revert", onclick: () => confirm(true, "pad-revert-yes") }, "Revert to default…") : null,
    ])));
}

/** Import of a file that holds a pad layout, shown in place of the device import card. */
export function padImportCard(rerender) {
  const { file, pad } = state.padPreview;
  const now = state.padLayout.layout;
  const fits = now && now.dials === pad.dials && now.actions.length === pad.codes.length;
  const close = () => { state.padPreview = null; rerender(); document.getElementById("device-import")?.focus(); };
  return el("section", { class: "card" },
    el("div", { class: "card-head" }, el("div", { class: "card-title" }, "Import a pad layout")),
    el("p", { role: "status" }, fits ? `${file}: ${pad.name}. This replaces what every key and dial of your pad sends.`
      : now ? `${file} is for a pad with other keys, so it can't be used on this one.` : `${file}: ${pad.name}. Plug in the pad to import it, and close Vial.`),
    el("div", { class: "test-actions" },
      fits ? el("button", { class: "btn primary", id: "pad-import-apply", onclick: () => { ask("apply", { pad }); state.padPreview = null; state.device = PAD; awaitingSave = true; rerender(); } }, "Replace") : null,
      el("button", { class: "btn", onclick: close }, "Cancel")));
}

const showing = () => state.page === "settings" && state.settingsTab === "devices";

function refresh(render) {
  if (!showing() || busy()) return;
  const id = document.activeElement?.id;
  render();
  if (id) document.getElementById(id)?.focus({ preventScroll: true });
}

export function receivePad(message, render) {
  state.pad = { state: message.state, name: message.name };
  refresh(render);
}

export function receivePadLayout(message, render) {
  const { layout, saving, differs, failed } = message;
  state.padLayout = { layout, differs };
  if (message.message || failed) {
    note = message.message || "The pad did not take the change. Try again.";
    awaitingSave = false;
  } else if (awaitingSave && !saving && layout) {
    note = "Saved to the pad.";
    awaitingSave = false;
  }
  if (differs) note = "";
  if (!layout || differs) state.deviceRevert = false;
  refresh(render);
}

export function receivePadPreview(message, render) {
  state.padPreview = { file: message.file, pad: message.pad };
  render();
  document.getElementById("pad-import-apply")?.focus();
}

/** A key or dial was used on the pad; select it on the page. */
export function receivePadPress(message, render) {
  const { layout } = state.padLayout;
  if (!layout || state.device !== PAD || !showing() || busy()) return;
  const { keys } = parts(layout);
  if (message.index >= keys) return;
  selected = message.index;
  note = `You ${message.turned ? "turned" : "pressed"} ${nameOf(layout, selected).replace(/^[TB]/, (c) => `the ${c.toLowerCase()}`)}.`;
  refresh(render);
}

/** Sample pad for the design preview, which has no host. */
export function samplePad() {
  if (bridge) return;
  const tap = (value) => ({ type: "tap", value });
  state.padLayout = { differs: false, layout: { name: "LadisPad", dials: 2, hasDefault: true, actions: [
    ...Array.from({ length: 11 }, (_, i) => tap(`F${i + 13}`)), { type: "wheel", value: "down" }, { type: "wheel", value: "up" }, tap("VolumeDown"), tap("VolumeUp")] } };
}
