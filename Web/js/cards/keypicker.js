import { el } from "../dom.js";

// Keys a keyboard may not have (or the page never receives), so they are picked from a list. Names parse with KeyParser (Keys enum).
const GROUPS = [
  ["Function keys", Array.from({ length: 12 }, (_, i) => [`F${i + 13}`, `F${i + 13}`])],
  ["Browser", [["BrowserBack", "Browser back"], ["BrowserForward", "Browser forward"], ["BrowserRefresh", "Browser refresh"],
    ["BrowserStop", "Browser stop"], ["BrowserSearch", "Browser search"], ["BrowserFavorites", "Browser favorites"], ["BrowserHome", "Browser home"]]],
  ["Media", [["MediaPlayPause", "Play / pause"], ["MediaNextTrack", "Next track"], ["MediaPreviousTrack", "Previous track"], ["MediaStop", "Stop"],
    ["VolumeUp", "Volume up"], ["VolumeDown", "Volume down"], ["VolumeMute", "Volume mute"]]],
  ["Launch", [["LaunchMail", "Mail"], ["SelectMedia", "Media player"], ["LaunchApplication1", "My Computer"], ["LaunchApplication2", "Calculator"]]],
  ["Logitech", [["ActionsRing", "Actions Ring button"], ["MxRed", "MX Red"], ["MxButton1", "MX button1"], ["MxButton2", "MX button2"],
    ["ThumbWheelLeft", "Thumb wheel left"], ["ThumbWheelRight", "Thumb wheel right"],
    ...Array.from({ length: 8 }, (_, i) => [`G${i + 4}`, `G${i + 4}`])]],
  ["Other", [["Sleep", "Sleep"], ["Apps", "Menu key"], ["PrintScreen", "Print Screen"], ["Pause", "Pause"], ["Help", "Help"]]],
];

/** A keyboard icon button that opens a native list of keys that are hard to press. Calls onPick with the key name. */
export function keyPicker(onPick) {
  const select = el("select", { class: "key-select", title: "Pick a key from a list", "aria-label": "Pick a key from a list" },
    el("option", { value: "", hidden: "" }, "Select Key"),
    ...GROUPS.map(([label, keys]) => el("optgroup", { label }, ...keys.map(([value, text]) => el("option", { value }, text)))));
  select.addEventListener("change", () => {
    if (select.value) onPick(select.value);
    select.value = "";
  });
  // 57988 is "keyboard" in fonts/lucide.json; the select is transparent over it so the list stays native.
  return el("span", { class: "key-list" }, el("span", { class: "lucide", "aria-hidden": "true" }, String.fromCharCode(57988)), select);
}
