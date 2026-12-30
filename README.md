# AppKeys

AppKeys is a small Windows tray app that changes what your keys and mouse buttons do, depending on the app you're using. For example, a side button can switch tabs in your browser and paste in your editor.

![The AppKeys editor](docs/editor.png)

## Download and install

1. Open the [latest release](https://github.com/jsmilie/appkeys/releases/latest) and download `AppKeys-Setup-<version>-selfcontained.exe`.
2. Run it. Setup asks for administrator permission.
3. AppKeys starts in the system tray. Double-click its icon to open the editor.

Setup isn't code-signed, so Windows may show "Windows protected your PC". If you trust the download, choose **More info**, then **Run anyway**.

You need 64-bit Windows 10 or 11. .NET is included. The editor uses Microsoft Edge WebView2, which is already part of Windows 11. On Windows 10 you may have to install the [WebView2 Runtime](https://developer.microsoft.com/microsoft-edge/webview2/).

To update, run a newer setup file. Your profiles are kept.

## Getting started

1. In the editor, choose **New profile** and pick the app it applies to. Remaps under **Global** work in every app unless a profile overrides them.
2. Choose **Add remap**, click the box under **When I press**, and press the key or mouse button.
3. Under **Do**, set what should happen. Changes are saved automatically.

A new install comes with two examples you can change or delete: Caps Lock works as Escape, and the mouse side buttons switch browser tabs.

To start AppKeys when you sign in, right-click the tray icon and turn on **Start with Windows**. **Enabled** in the same menu turns all remaps off and on.

Remaps are paused while the editor is the active window.

## What it can do

- **Remap** keys, key combinations, mouse buttons and the wheel, for every app or per app. Keys can also have a double-tap action.
- **Macros** that press keys, type text, click, scroll, wait, or open an app. They run once, while held, or until pressed again.
- **Layer 2**, a second set of remaps you switch to with a key.
- **Action Ring**, a menu around the pointer with actions, folders and widgets.
- **Import and export** profiles to share them or move them to another PC.

## Supported devices

Any keyboard and mouse works. These get extra features, under **Settings > Devices**:

| Device | Extras |
|---|---|
| Logitech G604 | Remaps the G buttons and sets the mouse speed, without G HUB. AppKeys pauses this while G HUB is running. |
| Logitech MX Master 4 | Uses the extra buttons and thumb wheel as triggers, and plays haptic feedback. |
| [Ladispad](https://github.com/jsmilie/Ladispad) macro pad | Sets what its keys and dials send, and shows keys, profile, volume and more on its screen, with a live preview in Settings. Needs the `ladis_vial_screen.hex` firmware from that repo. Only one pad at a time. |

## Good to know

- Remaps don't work in apps that run as administrator, unless AppKeys does too.
- Your settings are in `%AppData%\AppKeys`. Uninstalling AppKeys leaves them there.
- If something goes wrong, look at `crash.log` in that folder, or use **Settings > Troubleshooting** to see what AppKeys receives.

## Build it yourself

You need the [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0), and [Inno Setup 6](https://jrsoftware.org/isinfo.php) for the installer.

```powershell
dotnet run -c Release
```

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File installer\build.ps1 -SelfContained
```

The installer ends up in `publish\`. How the code is organized is described in [.github/copilot-instructions.md](.github/copilot-instructions.md).

## License

AppKeys is available under the [MIT License](LICENSE).
