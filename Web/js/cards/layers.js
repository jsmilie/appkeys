import { send, scheduleSave } from "../bridge.js";
import { el } from "../dom.js";
import { render } from "../render.js";
import { state } from "../state.js";

const LAYERS = [[1, "Layer 1"], [2, "Layer 2"]];

function segmented(label, current, pick) {
  return el("div", { class: "gesture layer-switch", role: "group", "aria-label": label },
    ...LAYERS.map(([value, text]) => el("button", {
      class: "gesture-option" + (current === value ? " active" : ""),
      type: "button", "aria-pressed": String(current === value),
      onclick: () => { if (current !== value) pick(value); },
    }, text)));
}

/** Sets the layer the host applies. The host echoes it back with a "layer" message, which is also how tray-menu changes arrive. */
export function setActiveLayer(layer) {
  state.layer = layer;
  send({ type: "setLayer", layer });
  render();
}

/** Always-visible control in the sidebar: which layer is live right now. */
export function renderActiveLayer() {
  const host = document.getElementById("layer-active");
  if (host) host.replaceChildren(segmented("Active layer", state.layer, setActiveLayer));
}

/** Settings card: the notification shown on every layer change. */
export function layerNoticeCard() {
  const box = el("input", { type: "checkbox", id: "layer-notice-toggle" });
  box.checked = state.config.layerNotice !== false;
  box.addEventListener("change", () => {
    state.config.layerNotice = box.checked;
    scheduleSave();
  });
  return el("section", { class: "card" },
    el("div", { class: "card-head" }, el("div", { class: "card-title" }, "Layer notification")),
    el("label", { class: "check-row", for: "layer-notice-toggle" }, box, "Show a notification when the layer changes"));
}

/** Tabs above the remaps list: which layer's mappings are being edited. */
export function editLayerTabs() {
  return segmented("Layer being edited", state.layerTab, (layer) => { state.layerTab = layer; render(); });
}
