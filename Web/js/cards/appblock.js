import { scheduleSave, send } from "../bridge.js";
import { el } from "../dom.js";
import { MAX_ARGS, MAX_PATH } from "../keys.js";
import { state } from "../state.js";

let pickTarget = null;

/** Called when the host returns a file chosen with Browse. */
export function receiveApp(path) {
  if (!path || !pickTarget) return;
  pickTarget(path);
  pickTarget = null;
}

/** Value cell for an app block: exe path (with a running-apps list and Browse) and optional arguments. */
export function appValue(a, rerender) {
  const listId = "app-paths";
  const options = state.processes
    .filter((p) => typeof p === "object" && p.path)
    .map((p) => el("option", { value: p.path, label: p.label }));

  const path = el("input", {
    class: "chip-input chip-text", type: "text", list: listId, maxlength: String(MAX_PATH),
    placeholder: "Path to the app, e.g. C:\\Program Files\\App\\app.exe", spellcheck: "false", "aria-label": "App path",
  });
  path.value = a.value;
  path.addEventListener("input", () => { a.value = path.value; scheduleSave(); });

  const running = el("select", { class: "chip-input", "aria-label": "Pick a running app" },
    el("option", { value: "", hidden: "" }, "Running apps..."),
    ...state.processes.filter((p) => p.path)
      .sort((x, y) => x.exe.localeCompare(y.exe, undefined, { sensitivity: "base" }))
      .map((p) => {
        const name = p.display ?? p.exe;
        return el("option", { value: p.path }, p.label && p.label !== name ? `${name} (${p.label})` : name);
      }));
  running.addEventListener("change", () => {
    if (!running.value) return;
    a.value = running.value; scheduleSave(); rerender();
  });
  const refresh = el("button", { class: "btn", "aria-label": "Refresh running apps" }, "Refresh");
  refresh.addEventListener("click", () => send({ type: "listProcesses" }));

  const browse = el("button", { class: "btn", "aria-label": "Browse for an app" }, "Browse");
  browse.addEventListener("click", () => {
    pickTarget = (picked) => { a.value = picked; scheduleSave(); rerender(); };
    send({ type: "browseApp" });
  });

  const args = el("input", {
    class: "chip-input chip-text", type: "text", maxlength: String(MAX_ARGS),
    placeholder: "Arguments (optional)", spellcheck: "false", "aria-label": "App arguments",
  });
  args.value = a.args ?? "";
  args.addEventListener("input", () => {
    if (args.value) a.args = args.value; else delete a.args;
    scheduleSave();
  });

  return el("span", { class: "app-value" },
    el("span", { class: "app-path" }, path, browse), el("span", { class: "app-path" }, running, refresh), args,
    el("datalist", { id: listId }, ...options));
}
