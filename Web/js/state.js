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
  foreground: null,
  battery: [],
  test: { on: false, target: "global", rows: [] },
  ring: { open: false, sel: "global", slot: 0, expanded: new Set(), picker: false, pickWidget: false, pickState: null, actionChild: null, folder: null, child: null },
};

export const isGlobal = () => state.sel === "global";
export const currentProfile = () => (isGlobal() ? null : state.config.profiles[state.sel]);
export const currentMap = () => (isGlobal() ? state.config.global : currentProfile().map);

/** Test target values: "global", "p:<profile index>" or "x:<exe name>". Maps to what the host expects. */
export function testPayload() {
  const [kind, value] = state.test.target.split(/:(.*)/s);
  if (kind === "p") return { profile: Number(value), exe: "" };
  if (kind === "x") return { profile: -1, exe: value };
  return { profile: -1, exe: "" };
}
