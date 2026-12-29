import { scheduleSave } from "../bridge.js";
import { ICONS, el } from "../dom.js";
import { state } from "../state.js";
import { iconContent } from "./icons.js";
import { MAX_CHILDREN, arcPoints, scalePoint } from "./layout.js";
import { addChild, globalRing, swapChildren } from "./model.js";
import { enableDrag } from "./drag.js";

const FOLDER_AT = { x: 0, y: -110 };
const place = (node, p) => { node.style.left = `calc(50% + ${p.x}px)`; node.style.top = `calc(50% + ${p.y}px)`; };

export function leaveFolder(rerender) {
  state.ring.folder = null;
  state.ring.child = null;
  state.ring.picker = false;
  rerender();
}

/** One folder, shown alone: the folder node on top and its children on an arc below, with an add node at each end. */
export function renderFolderStage(host, rerender, info) {
  const folder = info.slot;
  const editable = info.status !== "inherited";
  const kids = folder.children;
  const canAdd = editable && kids.length < MAX_CHILDREN;
  const slots = [];
  if (canAdd && kids.length) slots.push({ add: "start" });
  kids.forEach((child, index) => slots.push({ child, index }));
  if (canAdd) slots.push({ add: "end" });
  const compact = globalRing().compact === true;
  const points = arcPoints(FOLDER_AT, slots.length, Math.PI / 2).map((p) => scalePoint(p, compact)).reverse(); // angles grow clockwise, so flip to read left to right

  const crumb = el("div", { class: "ring-crumb" },
    el("button", { class: "icon-btn", "aria-label": "Back to the ring", title: "Back to the ring", html: ICONS.back, onclick: () => leaveFolder(rerender) }),
    el("span", {}, "Ring"), el("span", { class: "sep", "aria-hidden": "true" }, "/"), el("strong", {}, folder.label || "Folder"),
    el("span", { class: "count" }, `${kids.length} of ${MAX_CHILDREN}`));

  const head = el("button", { class: "node full own selected folder", "aria-label": `${folder.label || "Folder"}, folder` }, iconContent(folder));
  head.addEventListener("click", () => { state.ring.child = null; rerender(); });
  place(head, scalePoint(FOLDER_AT, compact));

  const nodes = slots.map((s, i) => {
    let node;
    if (s.add) {
      node = el("button", { class: "node full empty add", "aria-label": "Add action" }, el("span", { class: "slot-letter" }, "+"));
      node.addEventListener("click", () => {
        state.ring.child = addChild(folder, s.add === "start");
        state.ring.picker = false;
        state.ring.pickWidget = false;
        state.ring.actionChild = null;
        scheduleSave();
        rerender();
      });
    } else {
      const selected = state.ring.child === s.index;
      node = el("button", {
        class: ["node", "full", info.status, selected ? "selected" : ""].filter(Boolean).join(" "),
        "aria-label": s.child.label || `Child ${s.index + 1}`, "aria-pressed": String(selected),
      }, iconContent(s.child));
      node.addEventListener("click", () => { if (node.dataset.dragged) return; state.ring.child = s.index; state.ring.picker = false; rerender(); });
      node.dataset.drop = String(s.index);
      node.dataset.pos = String(s.index);
      if (editable) {
        const swap = (to) => {
          if (to < 0 || to >= kids.length || to === s.index) return;
          swapChildren(folder, s.index, to);
          if (state.ring.child === s.index) state.ring.child = to;
          scheduleSave();
          rerender();
          document.querySelector(`.ring-stage [data-pos="${to}"]`)?.focus();
        };
        node.addEventListener("keydown", (e) => {
          if (!e.altKey || (e.key !== "ArrowLeft" && e.key !== "ArrowRight")) return;
          e.preventDefault();
          swap(s.index + (e.key === "ArrowRight" ? 1 : -1));
        });
        enableDrag(node, host, {
          onMove: (e, down) => { node.style.translate = `${e.clientX - down.clientX}px ${e.clientY - down.clientY}px`; },
          onDrop: (over) => { node.style.translate = ""; if (over) swap(Number(over.dataset.drop)); },
        });
      }
    }
    place(node, points[i]);
    return node;
  });

  host.replaceChildren(crumb, head, ...nodes);
}
