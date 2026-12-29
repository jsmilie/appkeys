import { state } from "../state.js";
import { RING_COUNT, circlePoints } from "./layout.js";

/** Global ring data, created on first use so older configs and the browser preview work. */
export function globalRing() {
  const c = state.config;
  c.ring ??= { layout: "circle", style: "glass", compact: false, customTop: "#7C6CFF", customBottom: "#38BDF8", customGradient: true, customTransparency: 15, motion: true, haptics: true, hapticWave: 1, slots: [], points: [] };
  c.ring.style ??= "glass";
  if (c.ring.style === "violet") c.ring.style = "custom";
  c.ring.compact ??= false;
  c.ring.customTop ??= "#7C6CFF";
  c.ring.customBottom ??= "#38BDF8";
  c.ring.customGradient ??= true;
  c.ring.customTransparency ??= 15;
  c.ring.motion ??= true;
  c.ring.haptics ??= true;
  c.ring.hapticWave ??= 1;
  c.ring.slots ??= [];
  c.ring.points ??= [];
  return c.ring;
}

export const ringProfile = () => (state.ring.sel === "global" ? null : state.config.profiles[state.ring.sel]);
export const isGlobalRing = () => state.ring.sel === "global";

const findSlot = (list, pos) => list?.find((s) => s.pos === pos);

/** What position `pos` shows for the selected profile: the slot to display and where it comes from. */
export function slotState(pos) {
  const global = findSlot(globalRing().slots, pos);
  const profile = ringProfile();
  if (!profile) return { slot: global, global, status: global ? "own" : "empty" };
  if (!global) return { slot: null, global, status: "empty" };
  const over = findSlot(profile.ring, pos);
  if (!over) return { slot: global, global, status: "inherited" };
  return { slot: over.blank ? null : over, global, over, status: over.blank ? "blank" : "override" };
}

export function newSlot(pos) {
  return { pos, label: "", icon: "", macro: { mode: "once", actions: [] } };
}

export function addGlobalSlot(pos) {
  const ring = globalRing();
  const slot = newSlot(pos);
  ring.slots.push(slot);
  ring.slots.sort((a, b) => a.pos - b.pos);
  return slot;
}

export function removeGlobalSlot(pos) {
  const ring = globalRing();
  ring.slots = ring.slots.filter((s) => s.pos !== pos);
  for (const p of state.config.profiles) p.ring = (p.ring ?? []).filter((s) => s.pos !== pos);
}

/** Swaps the contents of positions a and b (either may be empty); profile overrides travel with their slot. */
export function swapGlobalSlots(a, b) {
  const remap = (list) => {
    for (const s of list ?? []) s.pos = s.pos === a ? b : s.pos === b ? a : s.pos;
    list?.sort((x, y) => x.pos - y.pos);
  };
  remap(globalRing().slots);
  for (const p of state.config.profiles) remap(p.ring);
}

export function swapChildren(folder, a, b) {
  [folder.children[a], folder.children[b]] = [folder.children[b], folder.children[a]];
  folder.children.forEach((c, i) => { c.pos = i; });
}

export function setOverride(pos, slot) {
  const profile = ringProfile();
  profile.ring = (profile.ring ?? []).filter((s) => s.pos !== pos);
  if (slot) profile.ring.push(slot);
  profile.ring.sort((a, b) => a.pos - b.pos);
  return slot;
}

export const copySlot = (slot) => structuredClone({ pos: slot.pos, label: slot.label, icon: slot.icon, macro: slot.macro, folder: slot.folder, children: slot.children, widget: slot.widget, icons: slot.icons });
export const blankSlot = (pos) => ({ pos, label: "", icon: "", macro: null, blank: true });

export const newFolder = (pos) => ({ pos, label: "Folder", icon: "folder", macro: null, folder: true, children: [] });
export const newWidget = (pos, kind, label) => ({ pos, label, icon: "", macro: null, widget: kind });

export function addGlobalFolder(pos) {
  const ring = globalRing();
  const slot = newFolder(pos);
  ring.slots.push(slot);
  ring.slots.sort((a, b) => a.pos - b.pos);
  return slot;
}

export function addGlobalWidget(pos, kind, label) {
  const ring = globalRing();
  const slot = newWidget(pos, kind, label);
  ring.slots.push(slot);
  ring.slots.sort((a, b) => a.pos - b.pos);
  return slot;
}

/** The folder currently open in the editor (null when none, or it no longer exists). */
export function focusedFolder() {
  if (state.ring.folder == null) return null;
  const info = slotState(state.ring.folder);
  return info.slot?.folder ? info : null;
}

/** Adds an empty child at the start or end of the folder's arc; returns its index. */
export function addChild(folder, atStart) {
  const child = newSlot(0);
  if (atStart) folder.children.unshift(child); else folder.children.push(child);
  folder.children.forEach((c, i) => { c.pos = i; });
  return atStart ? 0 : folder.children.length - 1;
}

export function removeChild(folder, index) {
  folder.children.splice(index, 1);
  folder.children.forEach((c, i) => { c.pos = i; });
}

/** Free-layout points always cover every position, starting on the circle. */
export function freePoints() {
  const ring = globalRing();
  const base = circlePoints();
  for (let i = 0; i < RING_COUNT; i++) ring.points[i] ??= base[i];
  return ring.points;
}

export const slotCount = () => globalRing().slots.length;
