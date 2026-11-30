// Mirrors RingLayout.cs; keep both in sync. Coordinates are pixels from the ring center.
export const RING_COUNT = 8;
export const MAX_RADIUS = 160;
export const MIN_GAP = 60;
export const LAYOUTS = [["circle", "Circle"], ["square", "Square"], ["oval", "Oval"], ["star", "Star"], ["free", "Free"]];
/** Look presets; the names match RingLook.cs and the .ring-stage[data-style] tokens. */
export const STYLES = [["glass", "Glass"], ["solid", "Solid"], ["light", "Light"], ["frost", "Frost"], ["custom", "Customize"]];
export const COMPACT_SCALE = 0.75;

const CIRCLE_R = 110, OVAL_X = 150, OVAL_Y = 90, SQUARE_H = 105, STAR_OUTER = 125, STAR_INNER = 68;

export function clampPoint(p) {
  const len = Math.hypot(p.x, p.y);
  return len <= MAX_RADIUS || len === 0 ? p : { x: (p.x * MAX_RADIUS) / len, y: (p.y * MAX_RADIUS) / len };
}

export function nodeAt(layout, i, free = []) {
  if (layout === "free" && free[i]) return clampPoint(free[i]);
  const a = -Math.PI / 2 + (i * 2 * Math.PI) / RING_COUNT;
  if (layout === "oval") return { x: OVAL_X * Math.cos(a), y: OVAL_Y * Math.sin(a) };
  if (layout === "star") {
    const r = i % 2 === 1 ? STAR_INNER : STAR_OUTER;
    return { x: r * Math.cos(a), y: r * Math.sin(a) };
  }
  if (layout === "square") {
    const t = ((i / RING_COUNT) * 4 + 0.5) % 4;
    const side = Math.floor(t), f = (t - side) * 2 * SQUARE_H;
    return [{ x: -SQUARE_H + f, y: -SQUARE_H }, { x: SQUARE_H, y: -SQUARE_H + f }, { x: SQUARE_H - f, y: SQUARE_H }, { x: -SQUARE_H, y: SQUARE_H - f }][side];
  }
  return { x: CIRCLE_R * Math.cos(a), y: CIRCLE_R * Math.sin(a) };
}

export const circlePoints = () => Array.from({ length: RING_COUNT }, (_, i) => nodeAt("circle", i));
export const scalePoint = (p, compact) => compact ? { x: p.x * COMPACT_SCALE, y: p.y * COMPACT_SCALE } : p;
export const unscalePoint = (p, compact) => compact ? { x: p.x / COMPACT_SCALE, y: p.y / COMPACT_SCALE } : p;

export const MAX_CHILDREN = 5;
const ARC_R = 120, ARC_STEP = (28 * Math.PI) / 180;

/** `count` points on an arc around `origin`, centered on direction `dir` (radians). */
export const arcPoints = (origin, count, dir) => Array.from({ length: count }, (_, i) => {
  const a = dir + (i - (count - 1) / 2) * ARC_STEP;
  return { x: origin.x + ARC_R * Math.cos(a), y: origin.y + ARC_R * Math.sin(a) };
});

export const CENTER_GAP = 50;
export const coversCenter = (p) => Math.hypot(p.x, p.y) < CENTER_GAP;

/** True when moving node i to p would put it closer than MIN_GAP to another node. */
export function overlaps(points, i, p) {
  return points.some((o, j) => j !== i && Math.hypot(o.x - p.x, o.y - p.y) < MIN_GAP);
}
