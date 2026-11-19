using Microsoft.Win32;

namespace AppKeys;

/// <summary>Menu colors. Values mirror the dark tokens in Web/css/tokens.css and the [data-theme="light"] block.</summary>
internal sealed record MenuPalette(
    Color Background, Color Hover, Color Pressed, Color Text, Color Disabled, Color Accent, Color Border, Color Separator)
{
    public static readonly MenuPalette Dark = new(
        Background: Color.FromArgb(0x12, 0x15, 0x1C),
        Hover: Color.FromArgb(0x1F, 0x24, 0x30),
        Pressed: Color.FromArgb(0x26, 0x2B, 0x38),
        Text: Color.FromArgb(0xE8, 0xEA, 0xF0),
        Disabled: Color.FromArgb(0x8A, 0x90, 0xA2),
        Accent: Color.FromArgb(0x7C, 0x6C, 0xFF),
        Border: Color.FromArgb(0x30, 0x34, 0x3F),
        Separator: Color.FromArgb(0x23, 0x27, 0x32));

    public static readonly MenuPalette Light = new(
        Background: Color.FromArgb(0xFF, 0xFF, 0xFF),
        Hover: Color.FromArgb(0xEE, 0xF0, 0xF7),
        Pressed: Color.FromArgb(0xE2, 0xE5, 0xF0),
        Text: Color.FromArgb(0x1A, 0x1D, 0x26),
        Disabled: Color.FromArgb(0x5D, 0x64, 0x78),
        Accent: Color.FromArgb(0x5B, 0x4B, 0xF0),
        Border: Color.FromArgb(0xD0, 0xD4, 0xE0),
        Separator: Color.FromArgb(0xE6, 0xE8, 0xF0));

    private const string PersonalizeKey = @"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize";

    /// <summary>Reads the Windows app theme. Read on every menu open, so a theme switch needs no restart.</summary>
    public static MenuPalette Current()
    {
        using var key = Registry.CurrentUser.OpenSubKey(PersonalizeKey);
        return key?.GetValue("AppsUseLightTheme") is int light && light != 0 ? Light : Dark;
    }
}
