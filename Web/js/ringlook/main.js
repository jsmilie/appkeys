import { ringSettingsPanel } from "../ring/settings.js";

const bridge = window.chrome?.webview;
const send = (message) => bridge?.postMessage(message);
const SAMPLE = {
  style: "glass", compact: false, customTop: "#7C6CFF", customBottom: "#38BDF8", customGradient: true, customTransparency: 15,
  layout: "circle", points: [], motion: true, haptics: true, hapticWave: 1, hapticLevel: 50,
};

let ring = null;
let saveTimer = 0;

// Short delay so dragging a color or slider writes a few times, not on every event.
function save() {
  clearTimeout(saveTimer);
  saveTimer = setTimeout(() => send({ type: "save", ring }), 150);
}

function render() {
  const { head, body } = ringSettingsPanel(ring, true, { save, onLook: () => {}, send });
  document.getElementById("look").replaceChildren(head, body);
}

bridge?.addEventListener("message", (e) => {
  if (e.data?.type !== "settings") return;
  ring = e.data.ring;
  render();
});

if (bridge) send({ type: "load" });
else { ring = SAMPLE; render(); }
