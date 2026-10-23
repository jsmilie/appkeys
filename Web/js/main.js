import { bridge, scheduleSave, send } from "./bridge.js";
import { addExe } from "./cards/apps.js";
import { renderLog } from "./cards/test.js";
import { receiveIcons } from "./icons.js";
import { render, renderSidebar } from "./render.js";
import { MAX_TEST_ROWS, currentProfile, state } from "./state.js";

const tap = (from, value) => ({ from, macro: { mode: "once", actions: [{ type: "tap", value }] } });

const SAMPLE = {
  global: [tap("CapsLock", "Escape")],
  profiles: [
    { name: "Browser", exe: ["chrome.exe", "msedge.exe"], map: [tap("XButton1", "Ctrl+Shift+Tab"), tap("XButton2", "Ctrl+Tab"), tap("MButton", "Ctrl+W")] },
    {
      name: "Notepad", exe: ["notepad.exe"],
      map: [{ from: "Ctrl+Shift+P", macro: { mode: "once", actions: [{ type: "text", value: "hello my dude" }, { type: "tap", value: "Enter" }, { type: "click", value: "Left" }] } }],
    },
    { name: "Spotify", exe: [], map: [] },
  ],
};

if (bridge) {
  bridge.addEventListener("message", (e) => {
    if (e.data.type === "config") {
      state.config = e.data.config;
      state.processes = e.data.processes;
      render();
    } else if (e.data.type === "processes") {
      state.processes = e.data.processes;
      render();
    } else if (e.data.type === "exeSelected") {
      if (e.data.exe) addExe(currentProfile(), e.data.exe, e.data.path);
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
