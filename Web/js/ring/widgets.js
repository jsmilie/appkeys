/** Widget kinds the host knows (RingWidgets.cs). `states` lists [state name, icon] pairs the node can show. */
export const WIDGETS = [
  { id: "mic", name: "Mic mute", hint: "Click mutes or unmutes the default microphone. The icon follows its state.", states: [["Live", "mic"], ["Muted", "mic-off"]] },
  { id: "appkeys", name: "AppKeys settings", hint: "Click opens the AppKeys editor to edit profiles.", states: [["Always", "app"]] },
];

export const widgetKind = (id) => WIDGETS.find((w) => w.id === id);

/** The icon a widget slot shows for one of its states: the slot's own choice, else the state's default. */
export const stateIcon = (slot, defaultIcon) => slot.icons?.[defaultIcon] || defaultIcon;

/** The icon shown in the editor, which has no live state: the first state. */
export const widgetIcon = (slot) => stateIcon(slot, widgetKind(slot.widget)?.states[0][1] ?? "");
