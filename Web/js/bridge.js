import { state } from "./state.js";

export const bridge = window.chrome?.webview;

export function send(message) {
  if (bridge) bridge.postMessage(message);
}

export function scheduleSave() {
  const revision = ++state.saveRevision;
  const status = document.getElementById("status");
  if (status) {
    status.textContent = "Saving…";
    status.classList.add("saving");
  }
  clearTimeout(state.saveTimer);
  state.saveTimer = setTimeout(() => {
    send({ type: "save", revision, config: state.config });
  }, 400);
}

export function confirmSave(revision) {
  if (revision !== state.saveRevision) return;
  const status = document.getElementById("status");
  if (!status) return;
  status.textContent = "All changes saved";
  status.classList.remove("saving");
}
