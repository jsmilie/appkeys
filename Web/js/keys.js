// Names written by the UI must parse with KeyParser in Config.cs; keep NAMED_CODES and its aliases in sync.
export const MAX_TEXT = 225; // keep in sync with MacroTypes.MaxText
export const MAX_LABEL = 60; // keep in sync with MacroTypes.MaxLabel
export const DEFAULT_DELAY = 50; // keep in sync with MacroTypes.DefaultDelay
export const DEFAULT_DOUBLE_TAP_WINDOW = 250; // keep in sync with InputEngine.DefaultDoubleTapWindow
export const CLICK_BUTTONS = [["Left", "Left click"], ["Right", "Right click"], ["MButton", "Middle click"], ["XButton1", "Mouse back"], ["XButton2", "Mouse forward"]];
export const MOUSE_LABELS = {
  MButton: "Middle click", XButton1: "Mouse back", XButton2: "Mouse forward",
  WheelUp: "Scroll up", WheelDown: "Scroll down", WheelLeft: "Scroll left", WheelRight: "Scroll right",
  ActionsRing: "Actions Ring button",
  MxRed: "MX Red", MxButton1: "MX button1", MxButton2: "MX button2",
  ThumbWheelLeft: "Thumb wheel left", ThumbWheelRight: "Thumb wheel right",
  // Buttons of a mouse with a device profile; keep in sync with ModKeys.GButtons. G12 and G13 are the G604's sideways wheel pushes.
  ...Object.fromEntries(Array.from({ length: 18 }, (_, i) => [`G${i + 3}`, `G${i + 3}`])),
};
export const MAX_WHEEL = 100; // keep in sync with MacroTypes.MaxWheel
export const MAX_PATH = 260; // keep in sync with MacroTypes.MaxPath
export const MAX_ARGS = 1000; // keep in sync with MacroTypes.MaxArgs
export const MAX_COOLDOWN = 2000; // keep in sync with Throttle.MaxCooldown
export const MAX_EVERY = 20; // keep in sync with Throttle.MaxEvery
export const MAX_WAVEFORM = 14; // keep in sync with MacroTypes.MaxWaveform
export const DEFAULT_HAPTIC_LEVEL = 50; // keep in sync with MacroTypes.DefaultHapticLevel
// Logitech's names for the haptic feature waveforms; the index is the waveform id.
export const WAVEFORM_NAMES = ["Sharp state change", "Damp state change", "Sharp collision", "Damp collision", "Subtle collision", "Happy alert", "Angry alert", "Completed", "Square", "Wave", "Firework", "Mad", "Knock", "Jingle", "Ringing"];
export const WHEEL_DIRECTIONS = [["up", "Scroll up"], ["down", "Scroll down"], ["left", "Scroll left"], ["right", "Scroll right"]];
export const KEY_LABELS = {
  Oem1: ";", Oemplus: "=", Oemcomma: ",", OemMinus: "-", OemPeriod: ".", Oem2: "/", Oem3: "`",
  Oem4: "[", Oem5: "\\", Oem6: "]", Oem7: "'", Back: "Backspace", Escape: "Esc", Next: "PageDown",
  Capital: "CapsLock", Return: "Enter", LCtrl: "Left Ctrl", RCtrl: "Right Ctrl", LShift: "Left Shift",
  RShift: "Right Shift", LAlt: "Left Alt", RAlt: "Right Alt", LWin: "Win", RWin: "Right Win",
};

const NAMED_CODES = {
  Enter: "Enter", Escape: "Escape", Space: "Space", Tab: "Tab", Backspace: "Back", Delete: "Delete",
  Insert: "Insert", Home: "Home", End: "End", PageUp: "PageUp", PageDown: "PageDown",
  ArrowUp: "Up", ArrowDown: "Down", ArrowLeft: "Left", ArrowRight: "Right", CapsLock: "CapsLock",
  ContextMenu: "Apps", PrintScreen: "PrintScreen", ScrollLock: "Scroll", Pause: "Pause", NumLock: "NumLock",
  Semicolon: "Oem1", Equal: "Oemplus", Comma: "Oemcomma", Minus: "OemMinus", Period: "OemPeriod",
  Slash: "Oem2", Backquote: "Oem3", BracketLeft: "Oem4", Backslash: "Oem5", BracketRight: "Oem6", Quote: "Oem7",
  NumpadMultiply: "Multiply", NumpadAdd: "Add", NumpadSubtract: "Subtract", NumpadDivide: "Divide",
  NumpadDecimal: "Decimal", NumpadEnter: "Enter",
  AudioVolumeUp: "VolumeUp", AudioVolumeDown: "VolumeDown", AudioVolumeMute: "VolumeMute",
  MediaPlayPause: "MediaPlayPause", MediaTrackNext: "MediaNextTrack", MediaTrackPrevious: "MediaPreviousTrack",
  MediaStop: "MediaStop", BrowserBack: "BrowserBack", BrowserForward: "BrowserForward",
  BrowserRefresh: "BrowserRefresh", BrowserHome: "BrowserHome", BrowserSearch: "BrowserSearch",
};

export const MODIFIER_CODES = {
  ControlLeft: ["LCtrl", "Ctrl"], ControlRight: ["RCtrl", "Ctrl"],
  ShiftLeft: ["LShift", "Shift"], ShiftRight: ["RShift", "Shift"],
  AltLeft: ["LAlt", "Alt"], AltRight: ["RAlt", "Alt"],
  MetaLeft: ["LWin", "Win"], MetaRight: ["RWin", "Win"],
};

export const DOUBLE_TAP_PREFIX = "DoubleTap:";
export const isDoubleTap = (text) => text?.startsWith(DOUBLE_TAP_PREFIX) ?? false;
export const triggerKey = (text) => isDoubleTap(text) ? text.slice(DOUBLE_TAP_PREFIX.length) : text;

const MOD_ORDER = ["Ctrl", "Shift", "Alt", "Win"];
const MOD_GENERIC = { Ctrl: "Ctrl", Control: "Ctrl", Shift: "Shift", Alt: "Alt", Win: "Win" };

/** Orders trigger modifiers as Ctrl, Shift, Alt, Win so equal triggers compare equal as text. */
export function canonicalTrigger(text) {
  if (!text) return text;
  const doubleTap = isDoubleTap(text);
  text = triggerKey(text);
  const parts = text.split("+").map((p) => p.trim()).filter(Boolean);
  const key = parts.pop();
  const mods = new Set(parts.map((p) => MOD_GENERIC[p] ?? p));
  const canonical = [...MOD_ORDER.filter((m) => mods.has(m)), ...[...mods].filter((m) => !MOD_ORDER.includes(m)), key].join("+");
  return doubleTap ? DOUBLE_TAP_PREFIX + canonical : canonical;
}

const STANDARD_KEY = /^([A-Z0-9]|NumPad\d|Oem.+|Multiply|Add|Subtract|Divide|Decimal)$/;

/** Display order for remaps: fewer modifiers first, special keys before letters, digits and punctuation, then natural text order. */
export function compareTriggers(a, b) {
  const rank = (text) => {
    const parts = canonicalTrigger(text).split("+");
    const key = parts.pop();
    return [parts.length, STANDARD_KEY.test(key) ? 1 : 0];
  };
  const [ma, sa] = rank(a);
  const [mb, sb] = rank(b);
  if (ma !== mb) return ma - mb;
  if (sa !== sb) return sa - sb;
  return canonicalTrigger(a).localeCompare(canonicalTrigger(b), undefined, { numeric: true, sensitivity: "base" });
}

export function keyName(code) {
  if (NAMED_CODES[code]) return NAMED_CODES[code];
  let m;
  if ((m = /^Key([A-Z])$/.exec(code))) return m[1];
  if ((m = /^Digit(\d)$/.exec(code))) return m[1];
  if ((m = /^Numpad(\d)$/.exec(code))) return "NumPad" + m[1];
  if (/^F\d{1,2}$/.test(code)) return code;
  return null;
}
