import { send, scheduleSave } from "../bridge.js";
import { ICONS, el } from "../dom.js";
import { render } from "../render.js";
import { state } from "../state.js";

export function appsCard(profile) {
  const list = el("datalist", { id: "running" }, ...state.processes.map((p) => {
    const process = typeof p === "string" ? { exe: p, label: p } : p;
    return el("option", { value: process.exe, label: process.label });
  }));
  const input = el("input", {
    class: "text-input", list: "running", placeholder: "Add app, e.g. chrome.exe", spellcheck: "false", "aria-label": "Add app executable",
  });
  const add = () => addExe(profile, input.value);
  input.addEventListener("keydown", (e) => { if (e.key === "Enter") add(); });
  input.addEventListener("change", add);

  const chips = profile.exe.map((exe, i) =>
    el("span", { class: "chip" }, exe,
    el("button", { "aria-label": `Remove ${exe}`, html: ICONS.x, onclick: () => { profile.exe.splice(i, 1); if (profile.exePaths) delete profile.exePaths[exe]; scheduleSave(); render(); } })));
  const sorted = state.processes
    .map((p) => (typeof p === "string" ? { exe: p, display: p, label: p } : p))
    .sort((a, b) => a.exe.localeCompare(b.exe, undefined, { sensitivity: "base" }));
  const processSelect = el("select", { class: "process-select", "aria-label": "Running process" },
    el("option", { value: "", ...(sorted.length ? { hidden: "" } : {}) }, sorted.length ? "Choose a running app…" : "No visible apps found"),
    ...sorted.map((p) => {
      const name = p.display ?? p.exe;
      return el("option", { value: p.exe }, p.label && p.label !== name ? `${name} (${p.label})` : name);
    }));
  const addProcess = () => {
    if (processSelect.value) addExe(profile, processSelect.value);
  };

  return el("section", { class: "card" },
    el("div", { class: "card-head" },
    el("div", { class: "card-title" }, "Applies to"),
    el("div", { class: "card-hint" }, "Matched by executable name")),
    el("div", { class: "chips" }, ...chips, input, list,
    el("button", { class: "btn", onclick: () => send({ type: "browseExe" }) }, "Browse"),
    processSelect,
    el("button", { class: "btn", onclick: addProcess }, "Add"),
    el("button", { class: "btn ghost", onclick: () => send({ type: "listProcesses" }) }, "Refresh")));
}

export function addExe(profile, value, path) {
  if (!profile || typeof value !== "string") return;
  let exe = value.trim().toLowerCase();
  if (!exe) return;
  if (!exe.includes(".")) exe += ".exe";
  if (!profile.exe.some((item) => item.toLowerCase() === exe)) profile.exe.push(exe);
  if (profile.name === "New profile" && profile.exe.length === 1) {
    const base = (state.processes.find((p) => p.exe === exe)?.display ?? exe).replace(/\.exe$/i, "");
    profile.name = base.charAt(0).toUpperCase() + base.slice(1);
  }
  path ??= state.processes.find((p) => p.exe === exe)?.path;
  if (path) (profile.exePaths ??= {})[exe] = path;
  scheduleSave();
  render();
  document.querySelector(".text-input")?.focus();
}
