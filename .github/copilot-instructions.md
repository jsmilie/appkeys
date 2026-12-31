# AppKeys

Windows tray app that remaps keyboard keys and mouse buttons per active application (a lightweight G HUB-style remapper). C# on .NET 10 with WinForms for the tray and a WebView2-hosted HTML/CSS/JS editor UI.

## Build and run

- Build: `dotnet build -c Release`
- Run: `dotnet run -c Release` (single instance, lives in the system tray)
- Preview the editor UI without the host: `cd Web; python -m http.server 8765`, then open `http://localhost:8765/index.html`. Without WebView2 the page loads built-in sample data.
- No test project yet.

## Architecture

| File | Role |
|---|---|
| `Program.cs` | Entry point, single-instance mutex |
| `TrayApp.cs` | Tray icon, owns the engine, watcher, config reload, autostart (HKCU Run key), editor window |
| `TrayMenu.cs` | Tray context menu items and DWM rounded corners |
| `AppIcon.cs` | Loads the embedded `assets\AppKeys.ico` at the system icon size (tray and editor window) |
| `AppMenuRenderer.cs` | `ToolStripProfessionalRenderer` that paints the menu from a `MenuPalette` |
| `MenuPalette.cs` | Dark and light menu colors (mirror `tokens.css`) and the Windows app-theme read, done on every menu open |
| `InputEngine.cs` | Matching, held-key and keyboard double-tap state; swallows mapped triggers and injects replacements via `SendInput` |
| `InputEngine.Hooks.cs` | `WH_KEYBOARD_LL` and `WH_MOUSE_LL` callbacks, wheel and XButton handling |
| `BurstFilter.cs` | Drops duplicate downs and ups of the same key within 30 ms (one mechanism for all mapped keys) |
| `ForegroundWatcher.cs` | `SetWinEventHook(EVENT_SYSTEM_FOREGROUND)`; reports the foreground exe name (lowercase) |
| `Injector.cs` | `SendInput` helpers (keys, modifier release, Unicode text, mouse buttons) and the `Marker` constant |
| `Output.cs` | `Output` base class and `KeyOutput` (a plain key remap) |
| `Macro.cs` | `MacroDef`/`MacroAction` models, `MacroTypes` constants, migration of the old `Map`/`Types` fields |
| `MacroSteps.cs` | Step classes per block type and `MacroCompiler`; a single key tap compiles to `KeyOutput` |
| `MacroWheel.cs` | `WheelStep`: scrolls in notches (sent by `Injector.SendWheel`) |
| `MacroApp.cs` | `AppStep`: focuses a running app (restoring a minimized window) or starts it; failures go to `AppStep.Failed` (tray balloon) |
| `Layers.cs` | `Layers`: the one active-layer value (1 or 2), `Set`/`Flip`, `Changed` event; not persisted, starts on layer 1 |
| `MacroLayer.cs` | `LayerStep` (on, off, flip) and `LayerHoldOutput` (hold-mode macro with a layer-on block turns layer 2 off on release or cancel) |
| `GMouse.cs` | Mouse service: takes over the buttons and speed of a mouse with a device profile over HID++ (host mode), hands them back on stop, pauses while G HUB runs |
| `DeviceProfile.cs`, `DeviceMap.cs`, `DeviceFile.cs` | `DeviceCatalog`: known mice, their factory defaults and cleaning; compiles a profile into mappings (held clicks and scrolling); `.appkeys-device.json` import and export |
| `MouseDpi.cs`, `MacroDpi.cs` | The current mouse speed and the levels it steps through; the `dpi` block and `DpiShiftOutput` (shifted speed lasts while held) |
| `TrayApp.GMouse.cs`, `EditorForm.GMouse.cs` | Picks the mouse in use and the speeds; passes its status and pressed buttons to the editor, device file dialogs |
| `TrayApp.Layers.cs` | Reacts to `Layers.Changed`: swaps the map, tells the editor, toasts on Layer 2 |
| `PadScreen.cs` | Macro pad screen service: finds the pad, runs a session, pauses while Vial is open, reports status. `PadChannel.cs` is the raw HID I/O |
| `PadState.cs`, `PadState.Draw.cs`, `PadAnimation.cs`, `PadCritter.cs` | What the pad shows and when it dims, shifts or turns off; its screens; key press effects. No I/O; the caller passes the time |
| `SystemVolume.cs` | Level and mute of the default playback device, read while the pad shows the volume |
| `PadLayout.cs`, `PadLayoutSync.cs` | Reads and writes what the pad's keys and dials send (VIA and Vial commands); keeps a copy in `pad-layout.json` and notices when a pad differs from it |
| `PadActions.cs`, `EditorForm.Pad.cs` | QMK keycodes to and from the editor's actions; bridge for the pad's page |
| `PadDemo.cs`, `EditorForm.PadDemo.cs` | Simulated pad screen in Settings: a second `PadState` that plays made-up events, and the timer that sends its images to the page |
| `PadLabels.cs` | Short text for what each trigger does. Typed text is never shown, only "Text" |
| `PadSession.cs` | `PadProtocol` (messages shared with the firmware) and sending only changed parts of the image |
| `PadCanvas.cs`, `PadKeys.cs`, `PadConfig.cs` | 128x32 image and font, QMK keycode names, settings |
| `TrayApp.Pad.cs`, `TrayApp.Startup.cs` | Passes profile, layer, key labels and running macro to the pad; start with Windows |
| `AppVersion.cs` | Version text: informational version with git hash, plus installed or dev |
| `CrashLog.cs` | `%AppData%\AppKeys\crash.log` |
| `installer\` | `AppKeys.iss` (Inno Setup) and `build.ps1` (publish + compile to `publish\AppKeys-Setup-<version>.exe`) |
| `MacroOutput.cs` | Async macro runner with once, hold and toggle modes; cancel releases every held key and button |
| `Trigger.cs` | `Combo`, `InputTrace`, `Trigger` (modifier mask plus key), `ModKeys` helpers |
| `ModifierState.cs` | Physical modifier state from non-injected hook events |
| `Config.cs` | `Config`/`Profile` models; `Macros` maps a trigger to its macro (`Map`/`Types` are legacy, read only to migrate); `DoubleTapWindow` is the global keyboard gesture interval |
| `KeyParser.cs` | Key names to VK codes, combo parsing |
| `ConfigStore.cs` | JSON at `%AppData%\AppKeys\profiles.json` |
| `ConfigMapper.cs` | Config <-> bridge DTOs |
| `ConfigStamp.cs` | Profile ids and host-side `Modified` times (bumped only when content changes) |
| `ExchangeFormat.cs` | `.appkeys.json` export/import file: envelope, version check, env-var path tokens |
| `ImportPlan.cs` | Compares an import file to current config by profile id; applies per-profile choices |
| `EditorForm.Exchange.cs` | Export/import file dialogs and bridge messages |
| `ExeCatalog.cs` | Exe name normalization, running process list |
| `EditorForm.cs` | WinForms host for WebView2; maps `Web/` to `https://appkeys.local/`; JSON message bridge |
| `Web/` | Editor UI, copied to the output folder: `index.html`, `js/` (ES modules, entry `main.js`, cards in `js/cards/`), `css/` (`tokens.css` plus one file per area) |
| `NativeMethods.cs` | All P/Invoke declarations |
| `assets/` | `AppKeys.ico` (exe, tray, window, installer icon) and `make_icon.py`, which regenerates it from the editor logo gradient |

Flow: foreground change -> `TrayApp.Apply()` picks the first profile whose `exe` list matches, merges the device profile, then the `global` map, then the profile map, and calls `InputEngine.SetMap`. While Layer 2 is active the maps come from `GlobalLayer2` then the profile's `Layer2` instead (no fall-through to layer 1; unmapped keys pass through; the device profile stays), and a layer change calls `InputEngine.SwapMap`, which keeps held triggers and running macros.

## Editor bridge

- JS to host: `{type:"load"}`, `{type:"save", config}`, `{type:"captureKeys", on}`, `{type:"testMode", on, profile, exe}`. Host to JS: `{type:"config", config, processes}`, `{type:"mediaKey", name}`.
- Settings (gear in the sidebar footer, `Web/js/settings.js`) has the tabs General, Devices, Import and export, and Troubleshooting (Test, haptic bench, Logitech probe). Test simulates a foreground app: `profile` is a profile index, or -1 to match `exe` against profile exe lists (no match means Global only). Leaving the tab stops testing.
- WebView2 never delivers browser and media keys (VK 0xA6 to 0xB3) to the page. While a capture is active the hook swallows them and posts `mediaKey` with the `Keys` name.
- Profiles carry host-owned `id` and `modified` (and `globalModified` on the config). The UI sends them back unchanged; after each save the host replies `{type:"stamps", globalModified, profiles:[{id, modified}]}` by index. Never set these in JS.
- Exchange: JS `exportProfiles {scope: "all"|"global"|profileId}`, `importProfiles`, `applyImport {keys}`, `cancelImport`. Host `importPreview {file, items}`, `exchangeDone {message}`, `exchangeError {message}`. Import keys are `"global"` or a profile id. Every applied import first copies `profiles.json` to `profiles.backup.json`.
- Mappings cross the bridge as arrays of `{from, macro:{mode, actions:[{type, value, delay?, amount?, args?}]}}` rows, not objects, because JS reorders integer-like keys such as `"1"`. Modes: `once`, `hold`, `toggle`. Block types: `tap`, `down`, `up`, `text`, `delay`, `click`, `wheel` (value is `up|down|left|right`, `amount` is 1-100 notches; hold a modifier with `down`/`up` blocks around it), `app` (value is an exe path, env vars expanded at run time and user-folder paths tokenized on export; `args` optional; focuses the app if running, else starts it). A plain remap is a once-mode macro with one `tap`. Keep `MAX_TEXT`, `MAX_WHEEL`, `MAX_PATH`, `MAX_ARGS` and `DEFAULT_DELAY` in `keys.js` in sync with `MacroTypes`. The app block's Browse uses `browseApp` and `appSelected` (separate from `browseExe`, which adds an exe to a profile).
- Layer 2: `profile.layer2` and `config.globalLayer2` use the same row format as `map` and `global` (optional; older files lack them). JS to host `{type:"setLayer", layer}`; host to JS `{type:"layer", layer}` (also `layer` in the `config` message). The `layer` block (`value` is `on|off|flip`) is not allowed in ring slots; a hold-mode macro with an `on` block is momentary, and Toggle mode is not offered for macros with a layer block. Export/import carries `layer2` per profile and in `global`.
- A mapping `from` value prefixed with `DoubleTap:` is a keyboard-only double-tap trigger. It requires two complete keydown/keyup cycles with matching modifiers; the global `doubleTapWindow` setting controls the gap. Mouse, wheel, HID, volume and media/browser inputs are not valid double-tap triggers. The indicator inside the trigger box (`cards/gesture.js`) opens the choice between Tap and Double tap.
- Mouse battery: a sleeping mouse does not answer, so `BatteryMonitor` keeps its last reading while its receiver or cable is connected, and retries every 30 seconds until it has one.
- Macro pad: `config.pad` `{enabled, brightness, timeoutSeconds, options}` with `options` `{showKey, showAction, showProfile, alerts, animation: none|ripple|burst|slide|sparkle|critter|random, idle: status|keys|clock|battery|critter|cycle|blank, cycle1, cycle2, cycle3, cycleSeconds}` (the cycle screens can be any idle screen except cycle and blank). The same for every profile, and not exported. Host to JS `{type:"padStatus", state: off|missing|firmware|paused|connected, name}`. The pad stays connected when `enabled` (the screen) is off. Keep the defaults in `cards/pad.js` in sync with `PadConfig.cs`.
- Pad screen preview (`cards/paddemo.js`): JS to host `{type:"padDemo", on, config, play: key|volume|profile|mic|macro|idle}` with `config.pad` as it is on the page; `play` is optional. Host to JS `{type:"padFrame", image}`, 512 bytes in base64 in the pad's own order. It runs until the page answers a frame with `on: false`. Never draw pad screens in JS: the preview must match the pad.
- Pad layout (`cards/padpage.js`): stored on the pad, first layer only, not part of the config. Host to JS `{type:"padLayout", layout: {name, dials, actions, hasDefault}|null, saving, differs, failed, message}`; `actions` lists the keys (push buttons of the dials last), then turn left and turn right per dial, each `{type: tap|click|wheel|none, value}` or null for what only Vial can set. Also `{type:"padPress", index, turned}` and `{type:"padPreview", file, pad}`. JS to host `{type:"pad", action: set {slot, value}|restore|keep|revert|apply {pad}|export}`. Exports share the `.appkeys-device.json` format, with `pad` instead of `device`.
- Device profiles: `config.devices` `[{model, name, enabled, builtIn, dpi: {levels, start}, defaultDpi, buttons: [{number, trigger, label, default, action}]}]`, one per mouse and the same in every app. `action` null means `default`; both are `{type: tap|click|wheel|dpi, value, amount?}`. Buttons send shared keys (F13 to F24) so app profiles work with any device; `ChainResolver` makes a button that sends F13 run what F13 does. Not part of the profile export: JS `exportDevice {device}`, `importDevice`; host `devicePreview {file, device}`, and the page applies it. `profile.dpi` `{levels, start}` is optional (exported; null uses the device). The `dpi` block has `value` `next|up|down|set|shift` and `amount` as the speed for `set` and `shift`; it always runs once per press and is not allowed in ring slots. Triggers `G3` to `G20` use codes above 0xFF, and reach a capture as `mediaKey`. A trigger capture records the shared key (F13 to F24) that the button sends in its device profile, or the button itself when it does anything else. Host to JS `{type:"gmouseStatus", state: off|missing|ghub|connected, name}` (name is the model) and `{type:"mouseButton", name}` (also for the MX Master 4) while the editor is active. Keep `cards/dpi.js` in sync with `MouseDpi.cs`.
- Press to find (`cards/find.js`): on a profile page, pressing a key or mouse button highlights its remap in that profile, on either layer. If there is none, F13 to F24 and mouse buttons get a banner with Add remap. It never blocks the key, and ignores navigation and editing keys, focused fields and running captures.
- The UI autosaves (debounced) and the host writes `profiles.json`; the file watcher then reloads the engine.
- Key names written by the UI must parse with `KeyParser` (`System.Windows.Forms.Keys` names plus aliases like `Ctrl`, `LCtrl`, `XButton1`). Update `NAMED_CODES` in `Web/js/keys.js` and the aliases in `KeyParser.cs` together.

## Gotchas

- Hook callbacks must stay fast and must never throw; keep the try/catch that falls through to `CallNextHookEx`.
- Injected events carry `Marker` in `dwExtraInfo` so the hooks ignore them and avoid loops. Do not drop it.
- `_held` in `InputEngine` makes key-up and repeats of a pressed trigger consumed even after a profile switch; keep that logic when changing `Handle`.
- Remaps are suspended while the editor window is active (`TrayApp._editorActive`) so key capture sees raw input.
- Text blocks send one character at a time with a pause (`TextStep.PaceMs`). Batched or fast Unicode input made Notepad repeat the next character; keep the pacing.
- `PadProtocol` must match `keymaps/vial/screen.h` in jsmilie/Ladispad. Every program with the raw HID interface open receives every answer, so never talk to the pad while Vial is running. Never write a layout to a pad without the user asking: a difference from the saved copy can be a change made in Vial.
- `GMouse` never writes the G604's memory. Host mode, silenced buttons and speed are lost when the mouse is switched off, so they are repeated on a timer and on reconnect events. HID++ root answers do not name the feature asked for, so another program's answer can be mistaken for ours; feature indexes are asked twice.
- On the pad, only real activity may reset the idle timer. If redraws did, the OLED would never turn off and would burn in.
- Everything runs on the UI thread (hooks, WinEvent, timers); `FileSystemWatcher` callbacks must marshal back. Capture the way back with `UiThread.Context()`, not `SynchronizationContext.Current`, which is not the WinForms one yet while `TrayApp` starts.
- JS modules need HTTP(S), not `file://`. `start()` is called only at the end of `Web/js/main.js`.
- Not supported: remapping in elevated windows (app must run elevated), mouse wheel outputs, hardware features (RGB, onboard memory, DPI other than the G604).

## Conventions

- Keep the engine free of UI dependencies; UI changes go in `Web/` and `EditorForm.cs`.
- Dropdowns are plain `<select>` elements, styled once in `css/select.css` (`appearance: base-select`). Give a prompt option such as "+ Add block" the `hidden` attribute so it is not listed as a choice.
- No frameworks in `Web/`; plain DOM helpers (`el()`), no raw colors, sizes or radii outside `Web/css/tokens.css`; use its variables.
- File size: aim for 200 lines or fewer per source file. At 300 lines, stop and split before adding more.
- Comments only for non-obvious constraints.

## Feature workflow

Use the `appkeys-feature-board` canvas and `docs/feature-board.json` to manage feature work. The board is the source of truth for feature scope and status. Use chat to discuss and refine ideas, then write agreed decisions back to the card.

- New ideas start in Backlog.
- Read and update cards through the canvas actions when available.
- When asked to flesh out or refine a feature, inspect the relevant code first, then discuss the feature with the user in chat. Do not silently choose behavior, scope, defaults, or acceptance criteria.
- Present a concise proposed direction, identify assumptions, give a recommendation, and ask focused questions about decisions that affect the result. Wait for the user's response before treating those decisions as agreed.
- Continue the conversation until the user confirms the proposed behavior and scope. Record only agreed decisions in the card's Spec.
- Add Plan steps after the Spec is agreed. Present the resulting Spec and Plan to the user for a final readiness check.
- End refinement by explicitly asking whether the feature is ready to begin work. Do not treat approval of the Spec as authorization to implement.
- Do not implement a Backlog card.
- The user authorizes work by telling the agent to build a card (or by moving it to In Progress themselves). Never start a card the user has not asked for.
- When starting work, the agent moves the card from Backlog to In Progress right away, before changing application code, using `update_feature` with `status: "in-progress"`.
- Before implementation, confirm which branch should contain the work. Multiple related cards may share a branch.
- Update Plan checkboxes and the Branch field while implementing.
- When the agent believes implementation is done, it moves the card from In Progress to Review with `status: "review"` and reports what was tested and what is still unverified.
- The agent never moves cards in any other direction. Only the user moves a card to Complete or back out of Review.
- Only the user moves a card to Complete.
- Never edit a Complete card (spec, plan, branch, title). Follow-up work, bugs and changes to completed behavior go in a Backlog card: update an existing Backlog card if one covers it, otherwise create a new one and link the related completed card by title.

## Roadmap

- Installer (self-contained publish plus Inno Setup or MSIX)
- Per-profile app icons, import/export of profiles
- Mouse button outputs and wheel remaps
