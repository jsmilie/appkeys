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
  path.addEventListener("focus", () => send({ type: "listProcesses" }));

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
    el("span", { class: "app-path" }, path, browse), args, el("datalist", { id: listId }, ...options));
}
