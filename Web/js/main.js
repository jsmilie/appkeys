import { bridge, confirmSave, scheduleSave, send } from "./bridge.js";
import { addExe } from "./cards/apps.js";
import { receiveApp } from "./cards/appblock.js";
import { receiveProbe } from "./cards/probe.js";
import { receiveDevicePreview, receiveGMouse, receiveMouseButton } from "./cards/devices.js";
import { findButton, startFind } from "./cards/find.js";
import { receivePad, receivePadLayout, receivePadPress, receivePadPreview, samplePad } from "./cards/padpage.js";
import { receiveDemoFrame } from "./cards/paddemo.js";
import { receiveTodoPath } from "./cards/todo.js";
import { renderLog } from "./cards/test.js";
import { renderActiveLayer } from "./cards/layers.js";
import { applyStamps, showImportDialog, toast } from "./exchange.js";
import { receiveIcons } from "./icons.js";
import { renderRing } from "./ring/editor.js";
import { render, renderBattery, renderForegroundStatus, renderSidebar } from "./render.js";
import { leaveSettings, openSettings } from "./settings.js";
import { MAX_TEST_ROWS, currentProfile, state } from "./state.js";

const tap = (from, value) => ({ from, macro: { mode: "once", actions: [{ type: "tap", value }] } });

const SAMPLE = {
  globalModified: "2026-01-05T14:30:00Z",
  showMacroOverlay: true,
  actionsRing: true,
  thumbSensitivity: 5,
  doubleTapWindow: 250,
  devices: [{
    model: "G604", name: "Logitech G604", enabled: true, builtIn: true,
    dpi: { levels: [800, 1600], start: 1600 }, defaultDpi: { levels: [400, 800, 1600, 3200], start: 1600 },
    buttons: [
      { number: 4, trigger: "G4", label: "G4", default: { type: "dpi", value: "shift", amount: 800 }, action: { type: "tap", value: "F15" } },
      { number: 5, trigger: "G5", label: "G5", default: { type: "click", value: "XButton1" }, action: { type: "tap", value: "F14" } },
      { number: 6, trigger: "G6", label: "G6", default: { type: "click", value: "XButton2" }, action: { type: "tap", value: "F13" } },
      { number: 7, trigger: "G7", label: "G7", default: { type: "tap", value: "3" }, action: { type: "tap", value: "F18" } },
      { number: 12, trigger: "G12", label: "Wheel left (G12)", default: { type: "wheel", value: "left" }, action: null },
      { number: 13, trigger: "G13", label: "Wheel right (G13)", default: { type: "wheel", value: "right" }, action: null },
    ],
  }],
  global: [tap("CapsLock", "Escape"), { from: "MxRed", macro: { mode: "once", actions: [{ type: "ring", value: "ring" }] } }],
  ring: {
    layout: "circle", points: [],
    slots: [
      { pos: 0, label: "Play/Pause", icon: "play", macro: { mode: "once", actions: [{ type: "tap", value: "MediaPlayPause" }] } },
      { pos: 1, label: "Screenshot", icon: "camera", macro: { mode: "once", actions: [{ type: "tap", value: "Win+Shift+S" }] } },
      { pos: 3, label: "Volume up", icon: "volume-2", macro: { mode: "once", actions: [{ type: "tap", value: "VolumeUp" }] } },
    ],
  },
  profiles: [
    { id: "p1", modified: "2026-02-01T09:00:00Z", name: "Browser", exe: ["chrome.exe", "msedge.exe"], ring: [{ pos: 1, label: "New tab", icon: "plus", macro: { mode: "once", actions: [{ type: "tap", value: "Ctrl+T" }] } }, { pos: 3, blank: true, label: "", icon: "", macro: null }], map: [tap("XButton1", "Ctrl+Shift+Tab"), tap("XButton2", "Ctrl+Tab"), tap("MButton", "Ctrl+W"), { from: "G10", macro: { mode: "once", actions: [{ type: "dpi", value: "shift", amount: 800 }] } }] },
    {
      id: "p2", modified: "2026-03-10T17:45:00Z", name: "Notepad", exe: ["notepad.exe"],
      map: [{ from: "Ctrl+Shift+P", macro: { mode: "once", actions: [{ type: "text", value: "hello my dude" }, { type: "tap", value: "Enter" }, { type: "click", value: "Left" }, { type: "wheel", value: "down", amount: 3 }] } }],
    },
    { id: "p3", modified: "2026-03-11T08:15:00Z", name: "Spotify", exe: [], map: [] },
  ],
};

if (bridge) {
  bridge.addEventListener("message", (e) => {
    if (e.data.type === "config") {
      clearTimeout(state.saveTimer);
      state.config = e.data.config;
      state.processes = e.data.processes;
      state.todoDefault = e.data.todoDefault;
      state.layer = e.data.layer ?? 1;
      if (e.data.version) document.getElementById("version").textContent = e.data.version;
      render();
    } else if (e.data.type === "layer") {
      state.layer = e.data.layer;
      renderActiveLayer();
    } else if (e.data.type === "stamps") {
      applyStamps(e.data);
      confirmSave(e.data.revision);
    } else if (e.data.type === "importPreview") {
      showImportDialog(e.data);
    } else if (e.data.type === "exchangeDone") {
      toast(e.data.message);
    } else if (e.data.type === "exchangeError") {
      toast(e.data.message, true);
    } else if (e.data.type === "processes") {
      state.processes = e.data.processes;
      render();
    } else if (e.data.type === "exeSelected") {
      if (e.data.exe) addExe(currentProfile(), e.data.exe, e.data.path);
    } else if (e.data.type === "todoSelected") {
      receiveTodoPath(e.data.path, render);
    } else if (e.data.type === "appSelected") {
      receiveApp(e.data.path);
    } else if (e.data.type === "icons") {
      receiveIcons(e.data.icons);
      renderSidebar();
      if (state.ring.open) renderRing();
    } else if (e.data.type === "trace") {
      state.test.rows.push(...e.data.events);
      if (state.test.rows.length > MAX_TEST_ROWS) state.test.rows.splice(0, state.test.rows.length - MAX_TEST_ROWS);
      renderLog();
    } else if (e.data.type === "foregroundStatus") {
      state.foreground = { exe: e.data.exe, profile: e.data.profile, active: e.data.active };
      renderForegroundStatus();
    } else if (e.data.type === "padStatus") {
      receivePad(e.data, render);
    } else if (e.data.type === "padLayout") {
      receivePadLayout(e.data, render);
    } else if (e.data.type === "padPress") {
      receivePadPress(e.data, render);
    } else if (e.data.type === "padFrame") {
      receiveDemoFrame(e.data);
    } else if (e.data.type === "padPreview") {
      receivePadPreview(e.data, render);
    } else if (e.data.type === "gmouseStatus") {
      receiveGMouse(e.data);
    } else if (e.data.type === "mouseButton") {
      receiveMouseButton(e.data.name);
      findButton(e.data.name);
    } else if (e.data.type === "devicePreview") {
      receiveDevicePreview(e.data, render);
    } else if (e.data.type === "battery") {
      state.battery = e.data.mice;
      renderBattery();
    } else if (e.data.type === "probeLog" || e.data.type === "probeState") {
      receiveProbe(e.data);
    } else if (e.data.type === "error") {
      alert(`${e.data.message}\n\nTry the action again.`);
    }
  });
}

document.getElementById("open-settings").addEventListener("click", openSettings);
startFind();

document.getElementById("add-profile").addEventListener("click", () => {
  leaveSettings();
  state.config.profiles.push({ name: "New profile", exe: [], map: [] });
  state.sel = state.config.profiles.length - 1;
  scheduleSave();
  render();
  const input = document.querySelector(".title-input");
  input?.focus();
  input?.select();
});

function start() {
  if (bridge) {
    send({ type: "load" });
  } else {
    // Opened in a plain browser (design preview): use sample data.
    state.config = structuredClone(SAMPLE);
    state.processes = ["chrome.exe", "code.exe", "msedge.exe", "spotify.exe"].map((exe) => ({ exe, label: exe }));
    state.pad = { state: "connected", name: "LadisPad" };
    samplePad();
    state.gmouse = { state: "connected", name: "G604" };
    state.battery = [{ name: "MX Master 4", percent: 12, charging: false }, { name: "Bluetooth Mouse", percent: 64, charging: false }];
    renderBattery();
    render();
  }
}

start();
