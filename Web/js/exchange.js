import { send } from "./bridge.js";
import { el } from "./dom.js";
import { currentProfile, state } from "./state.js";

const fmt = (iso) => (iso ? new Date(iso).toLocaleString() : "never");
const rows = (n) => `${n} remap${n === 1 ? "" : "s"}`;

export const modifiedText = (profile) =>
  `Modified ${fmt(profile ? profile.modified : state.config.globalModified)}`;

let toastTimer = 0;
export function toast(message, isError = false) {
  document.querySelector(".toast")?.remove();
  const node = el("div", { class: "toast" + (isError ? " error" : ""), role: "status" }, message);
  document.body.append(node);
  clearTimeout(toastTimer);
  toastTimer = setTimeout(() => node.remove(), isError ? 8000 : 4000);
}

// Host-assigned ids and Modified times come back after each save. Skip if the list changed meanwhile.
export function applyStamps(stamps) {
  state.config.globalModified = stamps.globalModified;
  if (stamps.profiles.length !== state.config.profiles.length) return;
  stamps.profiles.forEach((s, i) => Object.assign(state.config.profiles[i], { id: s.id, modified: s.modified }));
  const label = document.querySelector(".modified");
  if (label) label.textContent = modifiedText(currentProfile());
}

export const exportScope = (scope) => send({ type: "exportProfiles", scope });
export const startImport = () => send({ type: "importProfiles" });

export function exportCurrent(profile) {
  if (profile && !profile.id) return toast("Still saving this profile. Try again in a moment.", true);
  exportScope(profile ? profile.id : "global");
}

const CHOICES = {
  new: [["apply", "Add"], ["skip", "Skip"]],
  different: [["apply", "Use imported"], ["skip", "Keep existing"]],
};

export function showImportDialog(preview) {
  const picks = new Map(preview.items.map((i) => [i.key, i.apply]));
  const close = () => { scrim.remove(); document.removeEventListener("keydown", onKey); };
  const cancel = () => { close(); send({ type: "cancelImport" }); };
  // With a dropdown open, Escape only closes its list.
  const onKey = (e) => { if (e.key === "Escape" && !scrim.querySelector("select:open")) cancel(); };

  const importBtn = el("button", { class: "btn primary", onclick: () => {
    close();
    send({ type: "applyImport", keys: [...picks].filter(([, on]) => on).map(([key]) => key) });
  } }, "Import");
  const refresh = () => { importBtn.disabled = ![...picks.values()].some(Boolean); };

  const scrim = el("div", { class: "modal-scrim", onclick: (e) => { if (e.target === scrim) cancel(); } },
    el("div", { class: "modal", role: "dialog", "aria-modal": "true", "aria-label": "Import profiles" },
      el("div", { class: "modal-head" },
        el("div", { class: "modal-title" }, "Import profiles"),
        el("div", { class: "modal-sub" }, `${preview.file}. A backup of your current profiles is saved first.`)),
      el("div", { class: "modal-body" }, ...preview.items.map((item) => itemRow(item, picks, refresh))),
      el("div", { class: "modal-foot" },
        el("button", { class: "btn", onclick: cancel }, "Cancel"), importBtn)));
  document.addEventListener("keydown", onKey);
  document.body.append(scrim);
  refresh();
  importBtn.focus();
}

function itemRow(item, picks, refresh) {
  const tag = { new: "New", different: "Differs", identical: "Identical" }[item.status];
  const newer = item.existingModified && new Date(item.importedModified) > new Date(item.existingModified);
  const meta = item.status === "new"
    ? `Imported: ${fmt(item.importedModified)}, ${rows(item.importedRows)}`
    : [
        `Existing: ${fmt(item.existingModified)}, ${rows(item.existingRows)}`,
        el("br"),
        el("span", { class: newer ? "newer" : "" }, `Imported: ${fmt(item.importedModified)}, ${rows(item.importedRows)}${newer ? " (newer)" : ""}`),
      ];

  let control;
  if (item.status === "identical") control = el("div", { class: "import-same" }, "Already up to date");
  else {
    const select = el("select", {
      class: "type-select", "aria-label": `Choice for ${item.name}`,
      onchange: (e) => { picks.set(item.key, e.target.value === "apply"); refresh(); },
    }, ...CHOICES[item.status].map(([value, label]) => el("option", { value }, label)));
    select.value = item.apply ? "apply" : "skip";
    control = select;
  }

  return el("div", { class: "import-item" },
    el("div", {},
      el("span", { class: "import-name" }, item.name),
      el("span", { class: "import-tag " + item.status }, tag),
      el("div", { class: "import-meta" }, ...[meta].flat())),
    control);
}
