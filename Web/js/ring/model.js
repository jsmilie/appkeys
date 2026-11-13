import { state } from "../state.js";
import { RING_COUNT, circlePoints } from "./layout.js";

/** Global ring data, created on first use so older configs and the browser preview work. */
export function globalRing() {
  const c = state.config;
  c.ring ??= { layout: "circle", style: "glass", motion: true, haptics: true, hapticWave: 1, slots: [], points: [] };
  c.ring.style ??= "glass";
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

export function setOverride(pos, slot) {
  const profile = ringProfile();
  profile.ring = (profile.ring ?? []).filter((s) => s.pos !== pos);
  if (slot) profile.ring.push(slot);
  profile.ring.sort((a, b) => a.pos - b.pos);
  return slot;
}

export const copySlot = (slot) => structuredClone({ pos: slot.pos, label: slot.label, icon: slot.icon, macro: slot.macro });
export const blankSlot = (pos) => ({ pos, label: "", icon: "", macro: null, blank: true });

/** Free-layout points always cover every position, starting on the circle. */
export function freePoints() {
  const ring = globalRing();
  const base = circlePoints();
  for (let i = 0; i < RING_COUNT; i++) ring.points[i] ??= base[i];
  return ring.points;
}

export const slotCount = () => globalRing().slots.length;
