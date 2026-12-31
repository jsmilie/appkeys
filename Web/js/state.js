export const MAX_TEST_ROWS = 200;

export const state = {
  config: { global: [], profiles: [] },
  processes: [],
  icons: {},
  sel: "global",
  saveTimer: 0,
  saveRevision: 0,
  armedDelete: null,
  page: "profiles",
  layer: 1,
  layerTab: 1,
  foreground: null,
  battery: [],
  pad: { state: "off", name: "" },
  padLayout: { layout: null, differs: false },
  padPreview: null,
  gmouse: { state: "off", name: "" },
  settingsTab: "general",
  device: null,
  deviceRevert: false,
  devicePreview: null,
  test: { on: false, target: "global", rows: [] },
  ring: { open: false, sel: "global", slot: 0, expanded: new Set(), picker: false, pickWidget: false, pickState: null, actionChild: null, folder: null, child: null },
};

export const isGlobal = () => state.sel === "global";
export const currentProfile = () => (isGlobal() ? null : state.config.profiles[state.sel]);
export const currentMap = () => {
  const global = isGlobal();
  const owner = global ? state.config : currentProfile();
  // Layer 2 lists are created on first use so older configs and new profiles need no migration.
  if (state.layerTab === 2) return (global ? (owner.globalLayer2 ??= []) : (owner.layer2 ??= []));
  return global ? owner.global : owner.map;
};

/** What the device profile of the mouse in use makes a button do, or undefined for a button without one. */
export function deviceAction(name) {
  const button = (state.config.devices ?? []).filter((d) => d.enabled).flatMap((d) => d.buttons).find((b) => b.trigger === name);
  return button && (button.action ?? button.default);
}

/** Test target values: "global", "p:<profile index>" or "x:<exe name>". Maps to what the host expects. */
export function testPayload() {
  const [kind, value] = state.test.target.split(/:(.*)/s);
  if (kind === "p") return { profile: Number(value), exe: "" };
  if (kind === "x") return { profile: -1, exe: value };
  return { profile: -1, exe: "" };
}
