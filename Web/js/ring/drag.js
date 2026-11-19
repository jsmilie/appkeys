const THRESHOLD = 4;

/**
 * Pointer drag for a ring node. Nodes that can receive a drop carry `data-drop`.
 * onMove(e, down, over) runs while dragging (`over` is the drop node under the pointer, or null);
 * onDrop(over) runs on release after a real drag.
 */
export function enableDrag(node, host, { onMove, onDrop }) {
  node.addEventListener("pointerdown", (down) => {
    if (down.button !== 0) return;
    let moved = false, over = null;
    node.setPointerCapture(down.pointerId);

    const hover = (e) => {
      const hit = document.elementFromPoint(e.clientX, e.clientY)?.closest("[data-drop]");
      const next = hit && hit !== node && host.contains(hit) ? hit : null;
      if (next === over) return;
      over?.classList.remove("drop");
      next?.classList.add("drop");
      over = next;
    };
    const move = (e) => {
      if (!moved && Math.hypot(e.clientX - down.clientX, e.clientY - down.clientY) < THRESHOLD) return;
      if (!moved) { moved = true; node.classList.add("dragging"); }
      hover(e);
      onMove(e, down, over);
    };
    const up = () => {
      node.removeEventListener("pointermove", move);
      node.removeEventListener("pointerup", up);
      node.removeEventListener("pointercancel", up);
      node.classList.remove("dragging");
      over?.classList.remove("drop");
      if (!moved) return;
      node.dataset.dragged = "1";
      setTimeout(() => delete node.dataset.dragged);
      onDrop(over);
    };
    node.addEventListener("pointermove", move);
    node.addEventListener("pointerup", up);
    node.addEventListener("pointercancel", up);
  });
}
