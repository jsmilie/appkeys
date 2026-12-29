/** Widget kinds the host knows (RingWidgets.cs). `states` lists [state name, icon] pairs the node can show. */
export const WIDGETS = [
  { id: "mic", name: "Mic mute", hint: "Click mutes or unmutes the default microphone. The icon follows its state.", states: [["Live", "mic"], ["Muted", "mic-off"]] },
  { id: "appkeys", name: "AppKeys settings", hint: "Click opens the AppKeys editor to edit profiles.", states: [["Always", "app"]] },
  { id: "lock", name: "Lock computer", hint: "Click locks Windows. Use this instead of a Win+L macro, which Windows blocks for injected keys.", states: [["Always", "lock"]] },
  { id: "todo", name: "Todo list", hint: "Click opens a small notepad window with your todo list, kept in a markdown file you can change in Settings. Items can have a reminder.", states: [["Always", "list-todo"]] },
  { id: "ringlook", name: "Ring look", hint: "Click opens a small window to change the ring style, compact size and Customize colors. Changes apply to the live ring.", states: [["Always", "palette"]] },
  { id: "battery", name: "Mouse battery", hint: "Shows the battery of your connected mouse, with its percentage. The icon follows the level. A click does nothing, and the node is left out while no mouse is found.", states: [["Full", "battery-full"], ["Medium", "battery-medium"], ["Low", "battery-low"], ["Critical", "battery-warning"], ["Charging", "battery-charging"]] },
  { id: "layer", name: "Layer toggle", hint: "Click switches between Layer 1 and Layer 2. The icon follows the active layer.", states: [["Layer 1", "layers"], ["Layer 2", "layers-2"]] },
  { id: "minimize", name: "Minimize window", hint: "Click minimizes the window you are in. Hover to restore one of the last 3 minimized windows. Inside a folder a click restores the newest one.", states: [["Minimize", "minimize"]] },
];

export const widgetKind = (id) => WIDGETS.find((w) => w.id === id);

/** The icon a widget slot shows for one of its states: the slot's own choice, else the state's default. */
export const stateIcon = (slot, defaultIcon) => slot.icons?.[defaultIcon] || defaultIcon;

/** The icon shown in the editor, which has no live state: the first state. */
export const widgetIcon = (slot) => stateIcon(slot, widgetKind(slot.widget)?.states[0][1] ?? "");
