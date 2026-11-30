import { scheduleSave } from "../bridge.js";
import { el } from "../dom.js";
import { state } from "../state.js";
import { enableDrag } from "./drag.js";
import { renderFolderStage } from "./folder.js";
import { iconContent } from "./icons.js";
import { RING_COUNT, circlePoints, clampPoint, coversCenter, nodeAt, overlaps, scalePoint, unscalePoint } from "./layout.js";
import { focusedFolder, freePoints, globalRing, isGlobalRing, slotState, swapGlobalSlots } from "./model.js";


const place = (node, p) => { node.style.left = `calc(50% + ${p.x}px)`; node.style.top = `calc(50% + ${p.y}px)`; };

/** The preview: nodes at their layout positions; empty positions are small dots that open into dashed placeholders. */
export function renderStage(host, rerender) {
  const open = focusedFolder();
  if (open) return renderFolderStage(host, rerender, open);
  const ring = globalRing();
  const free = ring.layout === "free";
  const draggable = free && isGlobalRing();
  const points = free ? freePoints() : [];
  const nodes = [];

  host.replaceChildren(
    el("div", { class: "ring-limit", "aria-hidden": "true" }),
    el("div", { class: "ring-center", "aria-hidden": "true" }));

  for (let i = 0; i < RING_COUNT; i++) {
    const info = slotState(i);
    const open = info.slot || info.status === "blank" || state.ring.expanded.has(i) || state.ring.slot === i;
    const selected = state.ring.slot === i;
    const name = info.slot?.label || `Position ${i + 1}`;
    const node = el("button", {
      class: ["node", open ? "full" : "small", info.status, selected ? "selected" : "", draggable ? "draggable" : ""].filter(Boolean).join(" "),
      "aria-label": `${name}, ${info.status}`, "aria-pressed": String(selected),
    }, info.slot ? iconContent(info.slot) : info.status === "blank" ? el("span", { class: "slot-letter" }, "/") : open ? el("span", { class: "slot-letter" }, "+") : null);
    const p = scalePoint(nodeAt(ring.layout, i, points), ring.compact);
    place(node, p);
    node.dataset.drop = String(i);
    node.dataset.pos = String(i);
    if (!isGlobalRing() && info.slot) node.title = "Rearranging is available in Global";
    node.addEventListener("click", () => {
      if (node.dataset.dragged) return;
      if (info.slot?.folder && state.ring.slot === i) { state.ring.folder = i; state.ring.child = null; state.ring.picker = false; }
      state.ring.slot = i;
      if (!info.slot) state.ring.expanded.add(i);
      rerender();
    });
    if (isGlobalRing() && info.slot) {
      node.addEventListener("keydown", (e) => {
        if (!e.altKey || (e.key !== "ArrowLeft" && e.key !== "ArrowRight")) return;
        e.preventDefault();
        moveTo(i, (i + (e.key === "ArrowRight" ? 1 : RING_COUNT - 1)) % RING_COUNT, rerender, host);
      });
    }
    if (draggable) enableDrag(node, host, {
      onMove: (e, down, over) => {
        const box = host.getBoundingClientRect();
        const q = unscalePoint(clampPoint({ x: e.clientX - box.left - box.width / 2, y: e.clientY - box.top - box.height / 2 }), ring.compact);
        if (over || overlaps(points, i, q) || coversCenter(q)) return;
        points[i] = q;
        place(node, scalePoint(q, ring.compact));
      },
      onDrop: (over) => (over ? moveTo(i, Number(over.dataset.drop), rerender, host) : scheduleSave()),
    });
    else if (isGlobalRing() && info.slot) enableDrag(node, host, {
      onMove: (e, down) => { node.style.translate = `${e.clientX - down.clientX}px ${e.clientY - down.clientY}px`; },
      onDrop: (over) => { node.style.translate = ""; if (over) moveTo(i, Number(over.dataset.drop), rerender, host); },
    });
    nodes.push(node);
    if (selected && info.slot?.label) {
      const tag = el("div", { class: "node-label" }, info.slot.label);
      place(tag, p);
      nodes.push(tag);
    }
  }
  const center = host.querySelector(".ring-center");
  if (draggable) {
    center.title = "Double-click to reset node positions";
    center.addEventListener("dblclick", () => { globalRing().points = circlePoints(); scheduleSave(); rerender(); });
  }
  host.append(...nodes);
}

/** Swaps the contents of two positions and keeps the moved node selected and focused. */
function moveTo(from, to, rerender, host) {
  if (from === to) return;
  swapGlobalSlots(from, to);
  if (state.ring.slot === from) state.ring.slot = to;
  scheduleSave();
  rerender();
  document.querySelector(`.ring-stage [data-pos="${to}"]`)?.focus();
}
