import { scheduleSave, send } from "../bridge.js";
import { el } from "../dom.js";
import { state } from "../state.js";

const shown = () => state.config.todoPath || state.todoDefault || "";

/** Settings card for the todo list file used by the Todo ring widget. */
export function todoCard(rerender) {
  const input = el("input", { class: "chip-input", id: "todo-path", type: "text", spellcheck: "false", "aria-label": "Todo file path" });
  input.value = shown();
  const setPath = (value) => {
    const path = value.trim();
    state.config.todoPath = path === state.todoDefault ? "" : path;
    scheduleSave();
    rerender();
  };
  input.addEventListener("change", () => setPath(input.value));
  return el("section", { class: "card" },
    el("div", { class: "card-head" }, el("div", { class: "card-title" }, "Todo list")),
    el("p", { class: "test-note" }, "The Todo ring widget keeps its list in this markdown file. Changing the path does not move the old file; a new path starts with whatever that file already holds."),
    el("label", { class: "test-note", for: "todo-path" }, "File"),
    input,
    el("div", { class: "test-actions" },
      el("button", { class: "btn", onclick: () => send({ type: "browseTodo" }) }, "Browse\u2026"),
      el("button", { class: "btn", onclick: () => setPath(state.todoDefault || "") }, "Use default")));
}

/** The host replied to Browse with the chosen file, or null if the dialog was cancelled. */
export function receiveTodoPath(path, rerender) {
  if (!path) return;
  state.config.todoPath = path === state.todoDefault ? "" : path;
  scheduleSave();
  rerender();
}
