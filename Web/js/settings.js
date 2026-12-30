import { send } from "./bridge.js";
import { renderLog, setTest, testCard } from "./cards/test.js";
import { el } from "./dom.js";
import { exportScope, startImport } from "./exchange.js";
import { deviceCards, devicePage, importDeviceCard } from "./cards/devices.js";
import { hapticCard } from "./cards/haptic.js";
import { indicatorCard } from "./cards/indicators.js";
import { layerNoticeCard } from "./cards/layers.js";
import { PAD, padDeviceCard, padImportCard, padPage } from "./cards/padpage.js";
import { probeCard, stopProbe } from "./cards/probe.js";
import { ringCard } from "./cards/ring.js";
import { doubleTapCard } from "./cards/doubletap.js";
import { todoCard } from "./cards/todo.js";
import { render } from "./render.js";
import { state } from "./state.js";

const TABS = [
  ["general", "General", (rerender) => [indicatorCard(), layerNoticeCard(), doubleTapCard(), todoCard(rerender)]],
  ["devices", "Devices", devicesTab],
  ["exchange", "Import and export", () => [exchangeCard()]],
  ["trouble", "Troubleshooting", (rerender) => [testCard(rerender), hapticCard(), probeCard()]],
];

function devicesTab(rerender) {
  if (state.device === PAD) return padPage(rerender);
  const page = state.device && devicePage(rerender);
  return page || [...deviceCards(rerender), padDeviceCard(rerender), ringCard(), state.padPreview ? padImportCard(rerender) : importDeviceCard(rerender)];
}

export function openSettings() {
  state.page = "settings";
  send({ type: "listProcesses" });
  render();
}

/** Testing keeps remaps live in this window, so it must not go on while something else is being edited. */
function leaveTab() {
  stopProbe();
  if (state.test.on) setTest(false);
  state.device = null;
  state.deviceRevert = false;
  state.devicePreview = null;
  state.padPreview = null;
}

export function leaveSettings() {
  if (state.page !== "settings") return;
  state.page = "profiles";
  leaveTab();
}

function exchangeCard() {
  return el("section", { class: "card" },
    el("div", { class: "card-head" }, el("div", { class: "card-title" }, "AppKeys profiles")),
    el("p", { class: "test-note" }, "Share profiles as a .appkeys.json file. Every import first backs up your current profiles."),
    el("div", { class: "test-actions" },
      el("button", { class: "btn", onclick: startImport }, "Import…"),
      el("button", { class: "btn", onclick: () => exportScope("all") }, "Export all…")));
}

function tabBar(main) {
  return el("nav", { class: "tabs", "aria-label": "Settings sections" }, ...TABS.map(([id, label]) => el("button", {
    class: "tab" + (id === state.settingsTab ? " active" : ""), type: "button", "data-tab": id, "aria-current": id === state.settingsTab ? "page" : "false",
    onclick: () => {
      if (id === state.settingsTab && !state.device) return;
      leaveTab();
      state.settingsTab = id;
      renderSettings(main);
      main.scrollTop = 0;
      main.querySelector(`[data-tab="${id}"]`).focus();
    },
  }, label)));
}

export function renderSettings(main) {
  const rerender = () => { renderSettings(main); };
  const [, , cards] = TABS.find(([id]) => id === state.settingsTab);
  main.replaceChildren(
    el("div", { class: "header" }, el("div", { class: "title-static" }, "Settings")),
    tabBar(main),
    ...cards(rerender));
  renderLog();
}
