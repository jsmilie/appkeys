import fs from "node:fs";
import path from "node:path";
import crypto from "node:crypto";

export const FORMAT = "appkeys-feature-board";
export const VERSION = 3;
export const STATUSES = ["backlog", "in-progress", "review", "complete"];

const TEXT_FIELDS = { title: 200, spec: 10000, branch: 200 };
const MAX_ITEMS = 50;

const SEED = [
  "Installer (self-contained publish + Inno Setup or MSIX)",
  "Per-profile app icons",
  "Import/export of profiles",
  "Mouse button outputs",
  "Wheel remaps",
];

export class StoreError extends Error {
  constructor(code, message) {
    super(message);
    this.code = code;
  }
}

function newFeature(title, status = "backlog") {
  return {
    id: crypto.randomUUID(),
    title,
    status,
    spec: "",
    plan: [],
    branch: "",
  };
}

function corrupt(msg) {
  return new StoreError("corrupt", `${msg} Refusing to overwrite the file.`);
}

function validate(data) {
  if (!data || data.format !== FORMAT || data.version !== VERSION || !Array.isArray(data.features)) {
    throw corrupt("Board file is not a recognized appkeys-feature-board v3 file.");
  }
  for (const f of data.features) {
    if (!f || typeof f.id !== "string" || typeof f.title !== "string" || !STATUSES.includes(f.status)) {
      throw corrupt("Board file contains an invalid feature entry.");
    }
  }
  return data;
}

const V1_STATUS = { idea: "backlog", planned: "backlog", "in-progress": "in-progress", done: "complete" };

// v1 and v2 cards fold their extra fields into the single spec text so nothing is lost.
function migrate(data) {
  const str = (v) => (typeof v === "string" ? v.trim() : "");
  const checks = (label, items) =>
    Array.isArray(items) && items.length
      ? `${label}:\n` + items.map((i) => `- [${i.done ? "x" : " "}] ${str(i.text)}`).join("\n")
      : "";
  const qa = (items) =>
    Array.isArray(items) && items.length
      ? "Questions:\n" + items.map((i) => `- ${str(i.q)}${str(i.a) ? " -> " + str(i.a) : ""}`).join("\n")
      : "";
  return {
    format: FORMAT,
    version: VERSION,
    features: data.features.map((o) => {
      const status = data.version === 1 ? V1_STATUS[o?.status] : o?.status;
      if (!o || typeof o.id !== "string" || typeof o.title !== "string" || !STATUSES.includes(status)) {
        throw corrupt(`Board file contains an invalid v${data.version} feature entry.`);
      }
      const spec = [
        str(o.summary),
        str(o.behavior),
        str(o.outOfScope) && `Out of scope: ${str(o.outOfScope)}`,
        checks("Acceptance criteria", o.acceptance),
        qa(o.questions),
        str(o.notes),
      ]
        .filter(Boolean)
        .join("\n\n");
      const plan = Array.isArray(o.plan) ? o.plan.map((p) => ({ text: str(p.text), done: p.done === true })) : [];
      return { id: o.id, title: o.title, status, spec, plan, branch: str(o.branch) };
    }),
  };
}

function atomicWrite(file, data) {
  fs.mkdirSync(path.dirname(file), { recursive: true });
  const tmp = `${file}.${process.pid}.${crypto.randomUUID()}.tmp`;
  fs.writeFileSync(tmp, JSON.stringify(data, null, 2) + "\n", "utf8");
  fs.renameSync(tmp, file);
}

export function load(file) {
  if (!fs.existsSync(file)) {
    const data = { format: FORMAT, version: VERSION, features: SEED.map((t) => newFeature(t)) };
    atomicWrite(file, data);
    return data;
  }
  let parsed;
  try {
    parsed = JSON.parse(fs.readFileSync(file, "utf8"));
  } catch (e) {
    throw corrupt(`Board file is not valid JSON: ${e.message}.`);
  }
  if (parsed && parsed.format === FORMAT && (parsed.version === 1 || parsed.version === 2) && Array.isArray(parsed.features)) {
    const migrated = migrate(parsed);
    atomicWrite(file, migrated);
    return migrated;
  }
  return validate(parsed);
}

function text(value, name, max, required = false) {
  if (typeof value !== "string" || value.length > max || (required && !value.trim())) {
    throw new StoreError("invalid", `${name} must be a string up to ${max} characters${required ? " and not empty" : ""}.`);
  }
  return value.trim();
}

function list(value, name, shape) {
  if (!Array.isArray(value) || value.length > MAX_ITEMS) {
    throw new StoreError("invalid", `${name} must be an array of up to ${MAX_ITEMS} items.`);
  }
  return value.map((item) => shape(item ?? {}, name));
}

const checkItem = (i, name) => ({ text: text(i.text, `${name}[].text`, 500, true), done: i.done === true });

// Applies spec fields. Status is handled separately in updateFeature.
function applySpec(f, patch) {
  if (!patch || typeof patch !== "object") throw new StoreError("invalid", "Patch must be an object.");
  for (const [k, max] of Object.entries(TEXT_FIELDS)) {
    if (patch[k] !== undefined) f[k] = text(patch[k], k, max, k === "title");
  }
  if (patch.plan !== undefined) f.plan = list(patch.plan, "plan", checkItem);
}

function find(data, id) {
  const f = data.features.find((x) => x.id === id);
  if (!f) throw new StoreError("not-found", `No feature with id ${id}.`);
  return f;
}

export function addFeature(file, input) {
  const data = load(file);
  const { status, ...spec } = input ?? {};
  const f = newFeature(text(spec.title, "title", 200, true));
  if (status !== undefined && status !== "backlog") {
    throw new StoreError("invalid", "New features always start in backlog.");
  }
  applySpec(f, spec);
  data.features.push(f);
  atomicWrite(file, data);
  return f;
}

// actor "user" (the panel) may set any status; actor "agent" may only move backlog to in-progress and in-progress to review.
export function updateFeature(file, id, patch, actor) {
  const data = load(file);
  const f = find(data, id);
  const { status, ...spec } = patch ?? {};
  if (status !== undefined) {
    if (!STATUSES.includes(status)) throw new StoreError("invalid", `status must be one of: ${STATUSES.join(", ")}.`);
    const agentMove = (f.status === "backlog" && status === "in-progress") || (f.status === "in-progress" && status === "review");
    if (actor !== "user" && status !== f.status && !agentMove) {
      throw new StoreError("forbidden", "Only the user can move cards, except backlog to in-progress and in-progress to review.");
    }
  }
  applySpec(f, spec);
  if (status !== undefined) f.status = status;
  atomicWrite(file, data);
  return f;
}

export function removeFeature(file, id, actor) {
  const data = load(file);
  const f = find(data, id);
  if (actor !== "user" && f.status !== "backlog") {
    throw new StoreError("forbidden", "Only backlog cards can be removed by the agent.");
  }
  data.features.splice(data.features.indexOf(f), 1);
  atomicWrite(file, data);
}
