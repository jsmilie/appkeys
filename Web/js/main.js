import { bridge, scheduleSave, send } from "./bridge.js";
import { addExe } from "./cards/apps.js";
import { receiveApp } from "./cards/appblock.js";
import { renderLog } from "./cards/test.js";
import { applyStamps, exportScope, showImportDialog, startImport, toast } from "./exchange.js";
import { receiveIcons } from "./icons.js";
import { render, renderSidebar } from "./render.js";
import { MAX_TEST_ROWS, currentProfile, state } from "./state.js";

const tap = (from, value) => ({ from, macro: { mode: "once", actions: [{ type: "tap", value }] } });

const SAMPLE = {
  globalModified: "2026-01-05T14:30:00Z",
  global: [tap("CapsLock", "Escape")],
  profiles: [
    { id: "p1", modified: "2026-02-01T09:00:00Z", name: "Browser", exe: ["chrome.exe", "msedge.exe"], map: [tap("XButton1", "Ctrl+Shift+Tab"), tap("XButton2", "Ctrl+Tab"), tap("MButton", "Ctrl+W")] },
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
      if (e.data.version) document.getElementById("version").textContent = e.data.version;
      render();
    } else if (e.data.type === "stamps") {
      applyStamps(e.data);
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
    } else if (e.data.type === "appSelected") {
      receiveApp(e.data.path);
    } else if (e.data.type === "icons") {
      receiveIcons(e.data.icons);
      renderSidebar();
    } else if (e.data.type === "trace") {
      state.test.rows.push(...e.data.events);
      if (state.test.rows.length > MAX_TEST_ROWS) state.test.rows.splice(0, state.test.rows.length - MAX_TEST_ROWS);
      renderLog();
    } else if (e.data.type === "error") {
      alert(`${e.data.message}\n\nTry the action again.`);
    }
  });
}

document.getElementById("import-profiles").addEventListener("click", startImport);
document.getElementById("export-all").addEventListener("click", () => exportScope("all"));

document.getElementById("add-profile").addEventListener("click", () => {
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
    render();
  }
}

start();
