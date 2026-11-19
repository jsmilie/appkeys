import { send } from "./bridge.js";
import { state } from "./state.js";

export const MAX_STACKED_ICONS = 3;

const pending = new Set();

/** Data URLs for the first few exes of a profile that already have a loaded icon. */
export function profileIcons(profile) {
  return profile.exe
    .slice(0, MAX_STACKED_ICONS)
    .map((exe) => state.icons[profile.exePaths?.[exe]])
    .filter(Boolean);
}

/** Asks the host for icons not yet loaded or in flight. A null result is cached so failures are not retried. */
export function requestMissingIcons() {
  const paths = state.config.profiles
    .flatMap((p) => p.exe.slice(0, MAX_STACKED_ICONS).map((exe) => p.exePaths?.[exe]))
    .filter((path) => path && !(path in state.icons) && !pending.has(path));
  const unique = [...new Set(paths)];
  if (!unique.length) return;
  unique.forEach((path) => pending.add(path));
  send({ type: "getIcons", paths: unique });
}

export function receiveIcons(icons) {
  for (const [path, url] of Object.entries(icons)) {
    state.icons[path] = url;
    pending.delete(path);
  }
}
