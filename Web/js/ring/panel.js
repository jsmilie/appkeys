import { scheduleSave } from "../bridge.js";
import { macroCell } from "../cards/macro.js";
import { el } from "../dom.js";
import { state } from "../state.js";
import { iconContent, iconPicker } from "./icons.js";
import { stateIcon, widgetKind, WIDGETS } from "./widgets.js";
import { addGlobalFolder, addGlobalSlot, addGlobalWidget, blankSlot, copySlot, focusedFolder, isGlobalRing, newFolder, newSlot, newWidget, removeChild, removeGlobalSlot, setOverride, slotState } from "./model.js";

const MAX_LABEL = 40; // keep in sync with RingLayout.Cut in RingLayout.cs
const STATUS_TEXT = {
  own: "", empty: "Empty position", inherited: "Inherited from Global", override: "Overrides Global", blank: "Removed here: the Global slot is hidden in this profile",
};

/** Right-hand panel for the selected position. `rerender` redraws the whole screen; `refreshStage` only the preview. */
export function renderPanel(host, rerender, refreshStage) {
  const open = focusedFolder();
  if (open) return renderChildPanel(host, open, rerender, refreshStage);
  const pos = state.ring.slot;
  const info = slotState(pos);
  const global = isGlobalRing();
  const act = (fn) => () => { fn(); scheduleSave(); rerender(); };
  const parts = [el("div", {}, el("div", { class: "card-title" }, `Position ${pos + 1}`), el("div", { class: "card-hint" }, STATUS_TEXT[info.status]))];

  if (info.status === "empty" && !global) {
    parts.push(el("p", { class: "note" }, "Only Global adds positions to the ring."));
  } else if (info.status === "empty" || info.status === "blank") {
    // In a profile, filling a blank position overrides the hidden Global slot.
    const put = global
      ? { action: () => addGlobalSlot(pos), folder: () => addGlobalFolder(pos), widget: (w) => addGlobalWidget(pos, w.id, w.name) }
      : { action: () => setOverride(pos, newSlot(pos)), folder: () => setOverride(pos, newFolder(pos)), widget: (w) => setOverride(pos, newWidget(pos, w.id, w.name)) };
    parts.push(el("div", { class: "seg" },
      el("button", { class: "btn", onclick: act(() => { put.action(); state.ring.expanded.add(pos); }) }, "Add action"),
      el("button", { class: "btn", onclick: act(() => { put.folder(); state.ring.expanded.add(pos); }) }, "Add folder"),
      el("button", { class: "btn", onclick: () => { state.ring.pickWidget = !state.ring.pickWidget; rerender(); } }, "Add widget")));
    if (state.ring.pickWidget) parts.push(el("div", { class: "seg" }, ...WIDGETS.map((w) =>
      el("button", { class: "btn", title: w.hint, onclick: act(() => { state.ring.pickWidget = false; put.widget(w); state.ring.expanded.add(pos); }) }, w.name))));
    if (info.status === "blank") parts.push(el("button", { class: "btn", onclick: act(() => setOverride(pos, null)) }, "Show the Global slot again"));
  } else {
    const editable = info.status !== "inherited";
    parts.push(...slotFields(info.slot, editable, rerender, refreshStage));
    if (info.slot.folder) {
      const n = info.slot.children.length;
      parts.push(el("button", { class: "btn", onclick: () => { state.ring.folder = pos; state.ring.child = null; state.ring.picker = false; rerender(); } },
        `${editable ? "Edit" : "View"} children (${n})`));
    }
    if (global) parts.push(el("button", { class: "btn danger", onclick: act(() => removeGlobalSlot(pos)) }, "Remove position"));
    else parts.push(el("div", { class: "seg" },
      info.status === "inherited"
        ? el("button", { class: "btn", onclick: act(() => setOverride(pos, copySlot(info.global))) }, "Override here")
        : el("button", { class: "btn", onclick: act(() => setOverride(pos, null)) }, "Reset to Global"),
      el("button", { class: "btn danger", onclick: act(() => setOverride(pos, blankSlot(pos))) }, "Remove here")));
  }
  host.replaceChildren(...parts);
}

function slotFields(slot, editable, rerender, refreshStage, cellId = 1000 + slot.pos) {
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

  const fields = [field("Label", label)];
  if (slot.widget) {
    const kind = widgetKind(slot.widget);
    fields.push(el("p", { class: "note" }, kind?.hint ?? "Unknown widget."));
    for (const [name, icon] of kind?.states ?? []) {
      const shown = { icon: stateIcon(slot, icon), label: slot.label };
      const pickState = (chosen) => { slot.icons ??= {}; if (chosen === icon) delete slot.icons[icon]; else slot.icons[icon] = chosen; state.ring.pickState = null; scheduleSave(); rerender(); };
      fields.push(field(`Icon: ${name}`, el("div", { class: "icon-row" },
        el("span", { class: "icon-preview" }, iconContent(shown)),
        ...(editable ? [
          el("button", { class: "btn", onclick: () => { state.ring.pickState = state.ring.pickState === icon ? null : icon; rerender(); } }, "Choose icon"),
          slot.icons?.[icon] ? el("button", { class: "btn ghost", onclick: () => pickState(icon) }, "Reset") : null,
        ] : []))));
      if (editable && state.ring.pickState === icon) fields.push(iconPicker(shown.icon, pickState));
    }
    return fields;
  }
  fields.push(field("Icon", iconRow));
  if (editable && state.ring.picker) fields.push(iconPicker(slot.icon, pick));
  if (slot.folder) return fields;
  fields.push(field("Action", editable
    ? macroCell(slot, cellId, { slot: true })
    : el("p", { class: "note" }, "Runs the Global action. Override to change it.")));
  return fields;
}

/** Panel while a folder is open: edits the selected child like a top-level slot. */
function renderChildPanel(host, info, rerender, refreshStage) {
  const folder = info.slot;
  const editable = info.status !== "inherited";
  const index = state.ring.child;
  const child = index == null ? null : folder.children[index];
  const parts = [el("div", {}, el("div", { class: "card-title" }, child ? `${folder.label || "Folder"}: child ${index + 1}` : folder.label || "Folder"),
    el("div", { class: "card-hint" }, editable ? "Add up to 5 actions on the arc." : "Inherited from Global. Go back and override the folder to change its children."))];
  if (!child) {
    parts.push(el("p", { class: "note" }, folder.children.length ? "Select a child to edit it." : "Click the dashed node to add the first action."));
  } else {
    const key = `${state.ring.folder}:${index}`;
    const empty = !child.widget && !child.macro?.actions.length && state.ring.actionChild !== key;
    if (empty && editable) {
      parts.push(el("div", { class: "seg" },
        el("button", { class: "btn", onclick: () => { state.ring.actionChild = key; rerender(); } }, "Add action"),
        el("button", { class: "btn", onclick: () => { state.ring.pickWidget = !state.ring.pickWidget; rerender(); } }, "Add widget")));
      if (state.ring.pickWidget) parts.push(el("div", { class: "seg" }, ...WIDGETS.map((w) =>
        el("button", { class: "btn", title: w.hint, onclick: () => { state.ring.pickWidget = false; child.widget = w.id; child.label ||= w.name; child.icon = ""; child.macro = null; scheduleSave(); rerender(); } }, w.name))));
    } else {
      parts.push(...slotFields(child, editable, rerender, refreshStage, 2000 + state.ring.folder * 10 + index));
    }
    if (editable) parts.push(el("button", { class: "btn danger", onclick: () => { removeChild(folder, index); state.ring.child = null; state.ring.picker = false; state.ring.actionChild = null; scheduleSave(); rerender(); } }, "Remove child"));
  }
  host.replaceChildren(...parts);
}

const field = (name, body) => el("div", { class: "field" }, el("span", { class: "lbl" }, name), body);
