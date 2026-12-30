import { scheduleSave, send } from "../bridge.js";
import { ICONS, el } from "../dom.js";
import { state } from "../state.js";
import { DPI_HINT, dpiEditor } from "./dpi.js";
import { actionPicker } from "./deviceactions.js";

const HIT_MS = 2500;
let hitTimer = 0;

const devices = () => (state.config.devices ??= []);
const same = (a, b) => a.toLowerCase() === b.toLowerCase();

function statusText(device) {
  if (!device.enabled) return "Turned off";
  if (state.gmouse.state === "ghub") return "Paused while Logitech G HUB is running. Quit G HUB from its tray icon.";
  if (state.gmouse.state === "connected" && same(state.gmouse.name, device.model)) return "Connected";
  return "Not connected. Move the mouse to wake it.";
}

export function receiveGMouse(message) {
  state.gmouse = { state: message.state, name: message.name };
  for (const node of document.querySelectorAll("[data-device]")) {
    const device = devices().find((d) => d.model === node.dataset.device);
    if (device) node.textContent = statusText(device);
  }
}

const status = (device) => el("div", { class: "card-hint", role: "status", "data-device": device.model }, statusText(device));

/** The host saw a button of the mouse; mark its row on the device page. */
export function receiveMouseButton(name) {
  const row = document.querySelector(`[data-button="${name}"]`);
  if (!row) return;
  document.querySelector(".device-button.hit")?.classList.remove("hit");
  row.classList.add("hit");
  row.scrollIntoView({ block: "nearest" });
  document.getElementById("device-pressed").textContent = `You pressed ${row.dataset.label}.`;
  clearTimeout(hitTimer);
  hitTimer = setTimeout(() => row.classList.remove("hit"), HIT_MS);
}

/** One card per mouse on the Devices tab. */
export function deviceCards(rerender) {
  return devices().map((device) => el("section", { class: "card device-card" },
    el("div", {}, el("div", { class: "card-title" }, device.name), status(device)),
    el("button", { class: "btn", "data-open": device.model, onclick: () => { state.device = device.model; rerender(); document.getElementById("device-back")?.focus(); } }, "Edit device")));
}

export function importDeviceCard(rerender) {
  const found = state.devicePreview;
  const head = [
    el("div", { class: "card-head" }, el("div", { class: "card-title" }, "Add a device")),
    el("p", { class: "test-note" }, "Import a device profile file to add another mouse, or to replace the buttons and speeds of one listed here. Your app profiles are not changed."),
  ];
  if (!found) return el("section", { class: "card" }, ...head, el("button", { class: "btn", id: "device-import", onclick: () => send({ type: "importDevice" }) }, "Import device profile…"));

  const at = devices().findIndex((d) => same(d.model, found.device.model));
  const close = () => { state.devicePreview = null; rerender(); document.getElementById("device-import")?.focus(); };
  const apply = () => {
    if (at >= 0) devices()[at] = { ...found.device, enabled: devices()[at].enabled };
    else devices().push({ ...found.device, enabled: true });
    scheduleSave();
    close();
  };
  return el("section", { class: "card" }, ...head,
    el("p", { role: "status" }, `${found.file}: ${found.device.name}, ${found.device.buttons.length} buttons. ${at >= 0 ? "This replaces its current buttons and speeds." : "This adds a new device."}`),
    el("div", { class: "test-actions" },
      el("button", { class: "btn primary", id: "device-import-apply", onclick: apply }, at >= 0 ? "Replace" : "Add device"),
      el("button", { class: "btn", onclick: close }, "Cancel")));
}

export function receiveDevicePreview(message, rerender) {
  state.devicePreview = { file: message.file, device: message.device };
  rerender();
  document.getElementById("device-import-apply")?.focus();
}

/** The page of the opened mouse, or null when it no longer exists. */
export function devicePage(rerender) {
  const device = devices().find((d) => d.model === state.device);
  if (!device) return null;
  const leave = () => { state.device = null; state.deviceRevert = false; rerender(); document.querySelector(`[data-open="${CSS.escape(device.model)}"]`)?.focus(); };
  // Redrawing the page drops focus, so it is put back on the control that was used.
  const redraw = () => {
    const id = document.activeElement?.id;
    rerender();
    if (id) document.getElementById(id)?.focus({ preventScroll: true });
  };
  const box = el("input", { type: "checkbox", id: "device-enabled" });
  box.checked = device.enabled;
  box.addEventListener("change", () => { device.enabled = box.checked; scheduleSave(); redraw(); });
  return [
    el("button", { class: "btn device-back", id: "device-back", onclick: leave }, el("span", { html: ICONS.back }), "Devices"),
    el("section", { class: "card pad-card" },
      el("div", { class: "card-head" }, el("div", { class: "card-title" }, device.name), status(device)),
      el("label", { class: "check-row", for: "device-enabled" }, box, "Use this mouse in AppKeys"),
      el("p", { class: "test-note" }, "The mouse goes back to its own settings when AppKeys closes.")),
    el("section", { class: "card pad-card" },
      el("div", { class: "card-head" }, el("div", { class: "card-title" }, "Buttons")),
      el("p", { class: "test-note" }, "What each button sends in every app. Your app profiles decide what F13 to F24 do. A remap of the button itself, such as G6 in one profile, comes first."),
      el("p", { class: "test-note", id: "device-pressed", role: "status" }, device.enabled ? "Press a button on the mouse to find it here. Its action is paused while this window is active." : "Turn the mouse on above to use these."),
      el("div", { class: "device-buttons" }, ...device.buttons.map((button) =>
        el("div", { class: "device-button", "data-button": button.trigger, "data-label": button.label },
          el("span", {}, button.label), el("span", { class: "device-action" }, ...actionPicker(button, redraw)))))),
    el("section", { class: "card pad-card" },
      el("div", { class: "card-head" }, el("div", { class: "card-title" }, "Mouse speed")),
      dpiEditor(device.dpi, redraw),
      el("p", { class: "test-note" }, `${DPI_HINT} An app profile can use its own speeds instead.`)),
    actionsCard(device, rerender, leave),
  ];
}

function actionsCard(device, rerender, leave) {
  const ask = (on, focus) => { state.deviceRevert = on; rerender(); document.getElementById(focus)?.focus(); };
  const revert = () => {
    for (const button of device.buttons) button.action = null;
    device.dpi = structuredClone(device.defaultDpi);
    scheduleSave();
    ask(false, "device-revert");
  };
  const remove = () => {
    devices().splice(devices().indexOf(device), 1);
    scheduleSave();
    leave();
  };
  return el("section", { class: "card pad-card" },
    el("div", { class: "card-head" }, el("div", { class: "card-title" }, "Device profile")),
    state.deviceRevert
      ? el("p", { role: "alert" }, `Revert the ${device.name}? Its buttons and speeds go back to their defaults. Your app profiles are not changed.`)
      : el("p", { class: "test-note" }, "Export it to keep a copy or to use it on another PC."),
    el("div", { class: "test-actions" }, ...(state.deviceRevert ? [
      el("button", { class: "btn danger armed", id: "device-revert-yes", onclick: revert }, "Revert"),
      el("button", { class: "btn", onclick: () => ask(false, "device-revert") }, "Cancel"),
    ] : [
      el("button", { class: "btn", onclick: () => send({ type: "exportDevice", device }) }, "Export…"),
      el("button", { class: "btn", id: "device-revert", onclick: () => ask(true, "device-revert-yes") }, "Revert to default…"),
      device.builtIn ? null : el("button", { class: "btn danger", onclick: remove }, "Remove device"),
    ])));
}
