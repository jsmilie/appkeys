import { scheduleSave } from "../bridge.js";
import { macroCell } from "../cards/macro.js";
import { el } from "../dom.js";
import { state } from "../state.js";
import { iconContent, iconPicker } from "./icons.js";
import { addGlobalSlot, blankSlot, copySlot, isGlobalRing, removeGlobalSlot, setOverride, slotState } from "./model.js";

const MAX_LABEL = 40; // keep in sync with RingLayout.Cut in RingLayout.cs
const STATUS_TEXT = {
  own: "", empty: "Empty position", inherited: "Inherited from Global", override: "Overrides Global", blank: "Blank: hides the Global slot here",
};

/** Right-hand panel for the selected position. `rerender` redraws the whole screen; `refreshStage` only the preview. */
export function renderPanel(host, rerender, refreshStage) {
  const pos = state.ring.slot;
  const info = slotState(pos);
  const global = isGlobalRing();
  const act = (fn) => () => { fn(); scheduleSave(); rerender(); };
  const parts = [el("div", {}, el("div", { class: "card-title" }, `Position ${pos + 1}`), el("div", { class: "card-hint" }, STATUS_TEXT[info.status]))];

  if (info.status === "empty") {
    parts.push(global
      ? el("button", { class: "btn", onclick: act(() => { addGlobalSlot(pos); state.ring.expanded.add(pos); }) }, "Add action")
      : el("p", { class: "note" }, "Only Global adds positions to the ring."));
  } else if (info.status === "blank") {
    parts.push(el("button", { class: "btn", onclick: act(() => setOverride(pos, null)) }, "Show the Global slot again"));
  } else {
    const editable = info.status !== "inherited";
    parts.push(...slotFields(info.slot, editable, rerender, refreshStage));
    if (global) parts.push(el("button", { class: "btn danger", onclick: act(() => removeGlobalSlot(pos)) }, "Remove position"));
    else parts.push(el("div", { class: "seg" },
      info.status === "inherited"
        ? el("button", { class: "btn", onclick: act(() => setOverride(pos, copySlot(info.global))) }, "Override here")
        : el("button", { class: "btn", onclick: act(() => setOverride(pos, null)) }, "Reset to Global"),
      el("button", { class: "btn danger", onclick: act(() => setOverride(pos, blankSlot(pos))) }, "Blank")));
  }
  host.replaceChildren(...parts);
}

function slotFields(slot, editable, rerender, refreshStage) {
  const label = el("input", { class: "chip-input", type: "text", maxlength: String(MAX_LABEL), "aria-label": "Label", placeholder: "Shown under the node", ...(editable ? {} : { disabled: "" }) });
  label.value = slot.label;
  label.addEventListener("input", () => { slot.label = label.value; scheduleSave(); refreshStage(); });

  const pick = (name) => { slot.icon = name; state.ring.picker = false; scheduleSave(); rerender(); };
  const app = slot.macro?.actions.find((a) => a.type === "app" && a.value);
  const iconRow = el("div", { class: "icon-row" },
    el("span", { class: "icon-preview" }, iconContent(slot)),
    ...(editable ? [
      el("button", { class: "btn", onclick: () => { state.ring.picker = !state.ring.picker; rerender(); } }, "Choose icon"),
      app ? el("button", { class: "btn", onclick: () => pick(`exe:${app.value}`) }, "Use app icon") : null,
      slot.icon ? el("button", { class: "btn ghost", onclick: () => pick("") }, "Clear") : null,
    ] : []));

  const fields = [field("Label", label), field("Icon", iconRow)];
  if (editable && state.ring.picker) fields.push(iconPicker(slot.icon, pick));
  fields.push(field("Action", editable
    ? macroCell(slot, 1000 + slot.pos, { slot: true })
    : el("p", { class: "note" }, "Runs the Global action. Override to change it.")));
  return fields;
}

const field = (name, body) => el("div", { class: "field" }, el("span", { class: "lbl" }, name), body);
