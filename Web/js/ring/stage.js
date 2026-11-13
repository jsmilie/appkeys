import { scheduleSave } from "../bridge.js";
import { el } from "../dom.js";
import { state } from "../state.js";
import { iconContent } from "./icons.js";
import { RING_COUNT, clampPoint, nodeAt, overlaps } from "./layout.js";
import { freePoints, globalRing, isGlobalRing, slotState } from "./model.js";

const DRAG_THRESHOLD = 4;

const place = (node, p) => { node.style.left = `calc(50% + ${p.x}px)`; node.style.top = `calc(50% + ${p.y}px)`; };

/** The preview: nodes at their layout positions; empty positions are small dots that open into dashed placeholders. */
export function renderStage(host, rerender) {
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
    const p = nodeAt(ring.layout, i, points);
    place(node, p);
    node.addEventListener("click", () => {
      if (node.dataset.dragged) return;
      state.ring.slot = i;
      if (!info.slot) state.ring.expanded.add(i);
      rerender();
    });
    if (draggable) enableDrag(node, host, points, i);
    nodes.push(node);
    if (selected && info.slot?.label) {
      const tag = el("div", { class: "node-label" }, info.slot.label);
      place(tag, p);
      nodes.push(tag);
    }
  }
  host.append(...nodes);
}

function enableDrag(node, host, points, i) {
  node.addEventListener("pointerdown", (down) => {
    const box = host.getBoundingClientRect();
    const cx = box.left + box.width / 2, cy = box.top + box.height / 2;
    let moved = false;
    node.setPointerCapture(down.pointerId);

    const move = (e) => {
      if (!moved && Math.hypot(e.clientX - down.clientX, e.clientY - down.clientY) < DRAG_THRESHOLD) return;
      moved = true;
      const p = clampPoint({ x: e.clientX - cx, y: e.clientY - cy });
      if (overlaps(points, i, p)) return;
      points[i] = p;
      place(node, p);
    };
    const up = () => {
      node.removeEventListener("pointermove", move);
      node.removeEventListener("pointerup", up);
      node.removeEventListener("pointercancel", up);
      if (!moved) return;
      node.dataset.dragged = "1";
      scheduleSave();
      setTimeout(() => delete node.dataset.dragged);
    };
    node.addEventListener("pointermove", move);
    node.addEventListener("pointerup", up);
    node.addEventListener("pointercancel", up);
  });
}
