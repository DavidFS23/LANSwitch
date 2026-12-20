using System.Runtime.InteropServices;
using LANSwitch.Config;
using Microsoft.Win32;

namespace LANSwitch.Services;

public sealed record ThemePalette(
    bool IsDark,
    Color WindowBg,
    Color CardBg,
    Color CardHoverBg,
    Color CardActiveBg,
    Color CardBorder,
    Color Divider,
    Color Foreground,
    Color Muted,
    Color Subtle,
    Color AccentEthernet,
    Color AccentWiFi,
    Color AccentWarning,
    Color OkDot,
    Color OffDot,
    Color ButtonTextOnAccent
);

public static class ThemeHelper
{
    private const int DWMWA_USE_IMMERSIVE_DARK_MODE = 20;
    private const int DWMWA_WINDOW_CORNER_PREFERENCE = 33;
    private const int DWMWCP_ROUND = 2;

    [DllImport("dwmapi.dll", PreserveSig = true)]
    private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int attrValue, int attrSize);

    public static bool IsSystemAppsDark() => ReadPersonalizeBool("AppsUseLightTheme", defaultLight: false);

    public static bool IsSystemTaskbarLight() => ReadPersonalizeBool("SystemUsesLightTheme", defaultLight: false);

    public static bool ResolveDark(ThemeMode mode) => mode switch
    {
        ThemeMode.Dark => true,
        ThemeMode.Light => false,
        _ => IsSystemAppsDark()
    };

    private static bool ReadPersonalizeBool(string valueName, bool defaultLight)
    {
        try
        {
            using var key = Registry.CurrentUser.OpenSubKey(
                @"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize", false);
            if (key?.GetValue(valueName) is int val)
            {
                return valueName == "AppsUseLightTheme" ? val == 0 : val == 1;
            }
        }
        catch
        {
            // Ignore registry access failures and use defaults.
        }
        return valueName == "AppsUseLightTheme" ? !defaultLight : defaultLight;
    }

    public static ThemePalette GetPalette(bool isDark)
    {
        if (isDark)
        {
            return new ThemePalette(
                IsDark: true,
                WindowBg: Color.FromArgb(30, 32, 37),
                CardBg: Color.FromArgb(42, 45, 52),
                CardHoverBg: Color.FromArgb(52, 56, 65),
                CardActiveBg: Color.FromArgb(26, 56, 76),
                CardBorder: Color.FromArgb(62, 67, 78),
                Divider: Color.FromArgb(52, 56, 65),
                Foreground: Color.FromArgb(243, 244, 246),
                Muted: Color.FromArgb(182, 188, 198),
                Subtle: Color.FromArgb(136, 143, 156),
                AccentEthernet: Color.FromArgb(56, 189, 248),
                AccentWiFi: Color.FromArgb(74, 222, 128),
                AccentWarning: Color.FromArgb(250, 204, 21),
                OkDot: Color.FromArgb(108, 203, 95),
                OffDot: Color.FromArgb(115, 122, 134),
                ButtonTextOnAccent: Color.FromArgb(12, 22, 34)
            );
        }

        return new ThemePalette(
            IsDark: false,
            WindowBg: Color.FromArgb(248, 249, 251),
            CardBg: Color.FromArgb(255, 255, 255),
            CardHoverBg: Color.FromArgb(240, 244, 249),
            CardActiveBg: Color.FromArgb(228, 241, 253),
            CardBorder: Color.FromArgb(219, 225, 234),
            Divider: Color.FromArgb(226, 231, 238),
            Foreground: Color.FromArgb(24, 26, 30),
            Muted: Color.FromArgb(82, 90, 102),
            Subtle: Color.FromArgb(118, 126, 138),
            AccentEthernet: Color.FromArgb(2, 132, 199),
            AccentWiFi: Color.FromArgb(22, 163, 74),
            AccentWarning: Color.FromArgb(180, 83, 9),
            OkDot: Color.FromArgb(22, 163, 74),
            OffDot: Color.FromArgb(156, 163, 175),
            ButtonTextOnAccent: Color.FromArgb(255, 255, 255)
        );
    }

    public static void ApplyWindowChrome(IntPtr handle, bool isDark)
    {
        try
        {
            int dark = isDark ? 1 : 0;
            DwmSetWindowAttribute(handle, DWMWA_USE_IMMERSIVE_DARK_MODE, ref dark, sizeof(int));

            int corner = DWMWCP_ROUND;
            DwmSetWindowAttribute(handle, DWMWA_WINDOW_CORNER_PREFERENCE, ref corner, sizeof(int));
        }
        catch
        {
            // Windows 10 ignores DWMWA_WINDOW_CORNER_PREFERENCE cleanly.
        }
    }
}
