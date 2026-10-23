import { state } from "./state.js";

export const bridge = window.chrome?.webview;

export function send(message) {
  if (bridge) bridge.postMessage(message);
}

export function scheduleSave() {
  const status = document.getElementById("status");
  if (status) {
    status.textContent = "Saving…";
    status.classList.add("saving");
  }
  clearTimeout(state.saveTimer);
  state.saveTimer = setTimeout(() => {
    send({ type: "save", config: state.config });
    const s = document.getElementById("status");
    if (s) {
      s.textContent = "All changes saved";
      s.classList.remove("saving");
    }
  }, 400);
}
