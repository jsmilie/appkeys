import { send } from "./bridge.js";
import { renderLog, setTest, testCard } from "./cards/test.js";
import { el } from "./dom.js";
import { exportScope, startImport } from "./exchange.js";
import { hapticCard } from "./cards/haptic.js";
import { indicatorCard } from "./cards/indicators.js";
import { layerNoticeCard } from "./cards/layers.js";
import { padCard } from "./cards/pad.js";
import { probeCard, stopProbe } from "./cards/probe.js";
import { ringCard } from "./cards/ring.js";
import { thumbWheelCard } from "./cards/thumbwheel.js";
import { doubleTapCard } from "./cards/doubletap.js";
import { todoCard } from "./cards/todo.js";
import { render } from "./render.js";
import { state } from "./state.js";

export function openSettings() {
  state.page = "settings";
  send({ type: "listProcesses" });
  render();
}

/** Leaving Settings also stops testing, so live remaps never run while profiles are being edited. */
export function leaveSettings() {
  if (state.page !== "settings") return;
  state.page = "profiles";
  stopProbe();
  if (state.test.on) setTest(false);
}

function exchangeCard() {
  return el("section", { class: "card" },
    el("div", { class: "card-head" }, el("div", { class: "card-title" }, "Import and export")),
    el("p", { class: "test-note" }, "Share profiles as a .appkeys.json file. Every import first backs up your current profiles."),
    el("div", { class: "test-actions" },
      el("button", { class: "btn", onclick: startImport }, "Import…"),
      el("button", { class: "btn", onclick: () => exportScope("all") }, "Export all…")));
}

export function renderSettings(main) {
  const rerender = () => { renderSettings(main); };
  main.replaceChildren(
    el("div", { class: "header" }, el("div", { class: "title-static" }, "Settings")),
    el("p", { class: "subtitle" }, "Tools that apply to AppKeys as a whole, not to one profile."),
    testCard(rerender),
    indicatorCard(),
    layerNoticeCard(),
    ringCard(),
    thumbWheelCard(),
    doubleTapCard(),
    padCard(rerender),
    todoCard(rerender),
    hapticCard(),
    probeCard(),
    exchangeCard());
  renderLog();
}
