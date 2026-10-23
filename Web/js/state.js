export const MAX_TEST_ROWS = 200;

export const state = {
  config: { global: [], profiles: [] },
  processes: [],
  icons: {},
  sel: "global",
  saveTimer: 0,
  armedDelete: null,
  test: { on: false, profile: -1, rows: [] },
};

export const isGlobal = () => state.sel === "global";
export const currentProfile = () => (isGlobal() ? null : state.config.profiles[state.sel]);
export const currentMap = () => (isGlobal() ? state.config.global : currentProfile().map);
export const testProfile = () => (isGlobal() ? -1 : state.sel);
