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
| `TrayApp.cs` | Tray icon and menu, owns the engine, watcher, config reload, autostart (HKCU Run key), editor window |
| `InputEngine.cs` | `WH_KEYBOARD_LL` and `WH_MOUSE_LL` hooks; swallows mapped triggers and injects replacements via `SendInput` |
| `ForegroundWatcher.cs` | `SetWinEventHook(EVENT_SYSTEM_FOREGROUND)`; reports the foreground exe name (lowercase) |
| `Config.cs` | `Config`/`Profile` models, `KeyParser` (names to VK codes, combo parsing), `ConfigStore` (JSON at `%AppData%\AppKeys\profiles.json`) |
| `EditorForm.cs` | WinForms host for WebView2; maps `Web/` to `https://appkeys.local/`; JSON message bridge |
| `Web/` | Editor UI (`index.html`, `app.css`, `app.js`), copied to the output folder |
| `NativeMethods.cs` | All P/Invoke declarations |

Flow: foreground change -> `TrayApp.Apply()` picks the first profile whose `exe` list matches, merges `global` map then the profile map, and calls `InputEngine.SetMap`.

## Editor bridge

- JS to host: `{type:"load"}`, `{type:"save", config}`. Host to JS: `{type:"config", config, processes}`.
- Mappings cross the bridge as arrays of `{from, to}` pairs, not objects, because JS reorders integer-like keys such as `"1"`.
- The UI autosaves (debounced) and the host writes `profiles.json`; the file watcher then reloads the engine.
- Key names written by the UI must parse with `KeyParser` (`System.Windows.Forms.Keys` names plus aliases like `Ctrl`, `LCtrl`, `XButton1`). Update `NAMED_CODES` in `app.js` and the aliases in `Config.cs` together.

## Gotchas

- Hook callbacks must stay fast and must never throw; keep the try/catch that falls through to `CallNextHookEx`.
- Injected events carry `Marker` in `dwExtraInfo` so the hooks ignore them and avoid loops. Do not drop it.
- `_held` in `InputEngine` makes key-up and repeats of a pressed trigger consumed even after a profile switch; keep that logic when changing `Handle`.
- Remaps are suspended while the editor window is active (`TrayApp._editorActive`) so key capture sees raw input.
- Everything runs on the UI thread (hooks, WinEvent, timers); `FileSystemWatcher` callbacks must marshal back.
- JS `const` declarations are not hoisted: call `start()` only at the end of `app.js`.
- Not supported: remapping in elevated windows (app must run elevated), mouse buttons as outputs, hardware features (DPI, RGB, onboard memory).

## Conventions

- Keep the engine free of UI dependencies; UI changes go in `Web/` and `EditorForm.cs`.
- No frameworks in `Web/`; plain DOM helpers (`el()`), dark theme variables in `app.css`.
- Comments only for non-obvious constraints.

## Roadmap

- Installer (self-contained publish plus Inno Setup or MSIX)
- Per-profile app icons, import/export of profiles
- Mouse button outputs and wheel remaps
