import { ICONS, el } from "../dom.js";
import { render } from "../render.js";
import { state } from "../state.js";
import { loadLucide } from "./icons.js";
import { globalRing, isGlobalRing, slotCount } from "./model.js";
import { renderPanel } from "./panel.js";
import { openRingSettings } from "./settings.js";
import { renderStage } from "./stage.js";

const screen = () => document.getElementById("ring-screen");

/** Opens the full-screen ring editor on the given profile ("global" or a profile index). */
export function openRingEditor(sel) {
  state.ring.open = true;
  state.ring.sel = sel;
  state.ring.picker = false;
  state.ring.folder = null;
  state.ring.child = null;
  state.ring.expanded.clear();
  document.querySelector(".shell").hidden = true;
  document.getElementById("main").replaceChildren();
  screen().hidden = false;
  loadLucide(() => { if (state.ring.open) renderRing(); });
  renderRing();
}

export function closeRingEditor() {
  state.ring.open = false;
  screen().hidden = true;
  document.querySelector(".shell").hidden = false;
  render();
}

export function renderRing() {
  if (state.ring.sel !== "global" && !state.config.profiles[state.ring.sel]) state.ring.sel = "global";
  const ring = globalRing();
  const global = isGlobalRing();

  const profile = el("select", { class: "type-select", "aria-label": "Profile" },
    el("option", { value: "global" }, "Global"),
    ...state.config.profiles.map((p, i) => el("option", { value: String(i) }, p.name || "Untitled")));
  profile.value = String(state.ring.sel);
  profile.addEventListener("change", () => {
    state.ring.sel = profile.value === "global" ? "global" : Number(profile.value);
    state.ring.picker = false;
    state.ring.folder = null;
    state.ring.child = null;
    state.ring.expanded.clear();
    renderRing();
  });

  const stage = el("div", { class: "ring-stage", "data-style": ring.style, "data-compact": String(ring.compact === true) });
  applyCustomStyle(stage, ring);
  const panel = el("aside", { class: "ring-panel", "aria-label": "Position settings" });
  const refreshStage = () => renderStage(stage, renderRing);

  screen().replaceChildren(
    el("div", { class: "ring-top" },
      el("button", { class: "icon-btn", "aria-label": "Back", title: "Back", html: ICONS.back, onclick: closeRingEditor }),
      el("span", { class: "grow" }, "Action Ring"),
      profile,
      el("button", { class: "icon-btn", "data-ring-settings": "", "aria-label": "Ring settings", title: "Ring settings", html: ICONS.gear,
        onclick: () => openRingSettings(ring, global, renderRing) }),
      el("span", { id: "status", class: "status" }, "All changes saved")),
    el("div", { class: "ring-body" },
      el("div", { class: "ring-stage-wrap" },
        stage,
        el("p", { class: "note ring-note" }, global
          ? `${slotCount()} of 8 positions used. Click a dot to add or edit one.${ring.layout === "free" ? " Drag nodes to place them." : ""}`
          : "Positions and layout come from Global. Override or remove a slot for this profile.")),
      panel));
  refreshStage();
  renderPanel(panel, renderRing, refreshStage);
}

function applyCustomStyle(stage, ring) {
  if (ring.style !== "custom") return;
  const alpha = (100 - Math.max(0, Math.min(100, ring.customTransparency ?? 15))) / 100;
  const color = (value, fallback) => {
    const hex = /^#[0-9a-f]{6}$/i.test(value) ? value : fallback;
    return `${hex}${Math.round(alpha * 255).toString(16).padStart(2, "0")}`;
  };
  stage.style.setProperty("--rs-top", color(ring.customTop, "#7C6CFF"));
  stage.style.setProperty("--rs-bottom", color(ring.customGradient === false ? ring.customTop : ring.customBottom, "#38BDF8"));
  stage.style.setProperty("--rs-edge", color(ring.customTop, "#7C6CFF"));
  stage.style.setProperty("--rs-hot-top", color(ring.customTop, "#7C6CFF"));
  stage.style.setProperty("--rs-hot-bottom", color(ring.customGradient === false ? ring.customTop : ring.customBottom, "#38BDF8"));
  stage.style.setProperty("--rs-accent", ring.customTop || "#7C6CFF");
  stage.style.setProperty("--rs-ink", "#ffffff");
}
