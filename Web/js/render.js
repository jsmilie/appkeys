import { scheduleSave } from "./bridge.js";
import { appsCard } from "./cards/apps.js";
import { dpiCard } from "./cards/dpi.js";
import { remapsCard } from "./cards/remaps.js";
import { renderActiveLayer } from "./cards/layers.js";
import { setTest } from "./cards/test.js";
import { ICONS, el, isConnected } from "./dom.js";
import { exportCurrent, modifiedText } from "./exchange.js";
import { profileIcons, requestMissingIcons } from "./icons.js";
import { renderRing } from "./ring/editor.js";
import { leaveSettings, renderSettings } from "./settings.js";
import { currentMap, currentProfile, state } from "./state.js";

export function render() {
  if (state.ring.open) return renderRing();
  if (state.sel !== "global" && !state.config.profiles[state.sel]) state.sel = "global";
  const target = state.test.target;
  if (target.startsWith("p:") && !state.config.profiles[Number(target.slice(2))]) {
    state.test.target = "global";
    if (state.test.on) setTest(true);
  }
  renderSidebar();
  renderMain();
  requestMissingIcons();
}

export function renderSidebar() {
  const nav = document.getElementById("profiles");
  const item = (key, icon, name, sub, count) =>
    el("button", {
      class: "profile" + (state.page === "profiles" && state.sel === key ? " active" : ""),
      onclick: () => { leaveSettings(); state.sel = key; render(); },
    },
      icon,
      el("span", { class: "meta" }, el("div", { class: "name" }, name), el("div", { class: "sub" }, sub)),
      el("span", { class: "count" }, String(count)));
  const glyph = (svg) => el("span", { class: "ico", html: svg });
  const appIcon = (p) => {
    const urls = profileIcons(p);
    return urls.length
      ? el("span", { class: "ico stack" }, ...urls.map((url) => el("img", { src: url, alt: "" })))
      : glyph(ICONS.app);
  };

  nav.replaceChildren(
    item("global", glyph(ICONS.globe), "Global", "Every app", state.config.global.length),
    ...state.config.profiles.map((p, i) =>
      item(i, appIcon(p), p.name || "Untitled", p.exe.join(", ") || "No apps assigned", p.map.length)));
  renderForegroundStatus();
  renderActiveLayer();
}

export function renderBattery() {
  const list = document.getElementById("battery");
  if (!list) return;
  const mice = state.battery;
  list.hidden = mice.length === 0;
  list.replaceChildren(...mice.map((m) =>
    el("li", { class: m.percent <= 15 && !m.charging ? "low" : "" },
      el("span", { class: "mouse-name" }, m.name),
      el("span", { class: "mouse-level" }, `${m.percent}%${m.charging ? " charging" : ""}`))));
}

export function renderForegroundStatus() {
  const banner = document.getElementById("foreground-status");
  if (!banner) return;
  const status = state.foreground;
  if (!status || state.test.on) {
    banner.hidden = true;
    banner.replaceChildren();
    return;
  }

  banner.hidden = false;
  banner.replaceChildren(
    el("div", { class: "foreground-state" + (status.active ? " active" : "") }, status.active ? "Active app" : "Last active"),
    el("div", { class: "foreground-app" }, status.exe),
    el("div", { class: "foreground-profile" }, `Profile: ${status.profile}`));
}

export function renderMain() {
  const main = document.getElementById("main");
  main.classList.toggle("settings-page", state.page === "settings");
  document.getElementById("open-settings").classList.toggle("active", state.page === "settings");
  if (state.page === "settings") return renderSettings(main);
  const profile = currentProfile();
  const map = currentMap();

  const header = el("div", { class: "header" },
    profile
      ? el("input", {
          class: "title-input", value: profile.name, "aria-label": "Profile name", spellcheck: "false",
          oninput: (e) => { profile.name = e.target.value; renderSidebar(); scheduleSave(); },
        })
      : el("div", { class: "title-static" }, "Global"),
    el("span", { id: "status", class: "status" }, "All changes saved"),
    el("div", { class: "header-actions" },
      el("button", { class: "btn", onclick: () => exportCurrent(profile) }, "Export…"),
      profile ? deleteButton() : null));

  const subtitle = el("p", { class: "subtitle" },
    profile
      ? "These remaps apply only while one of the assigned apps is in focus, and override Global."
      : "These remaps apply in every app unless a profile overrides them.",
    el("span", { class: "modified" }, modifiedText(profile)));

  const profileHead = el("div", { class: "profile-head" }, header, subtitle);
  main.replaceChildren(...[profileHead,
    profile ? appsCard(profile) : null, profile ? dpiCard(profile, renderMain) : null, remapsCard(map)].filter(Boolean));
}

function deleteButton() {
  const armed = state.armedDelete === state.sel;
  const btn = el("button", {
    class: "btn danger" + (armed ? " armed" : ""),
    onclick: () => {
      if (!armed) {
        state.armedDelete = state.sel;
        setTimeout(() => { state.armedDelete = null; if (isConnected(btn)) renderMain(); }, 3000);
        return renderMain();
      }
      state.config.profiles.splice(state.sel, 1);
      state.sel = "global";
      state.armedDelete = null;
      scheduleSave();
      render();
    },
  }, el("span", { html: ICONS.trash }), armed ? "Click again to delete" : "Delete");
  return btn;
}
