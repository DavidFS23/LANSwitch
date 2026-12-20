using System.Reflection;

namespace LANSwitch.UI;

public enum TrayIconState
{
    Ethernet,
    WiFi,
    Switching,
    Off
}

public sealed class IconProvider : IDisposable
{
    private readonly Dictionary<string, Icon> _cache = new(StringComparer.OrdinalIgnoreCase);

    public Icon GetAppIcon() => LoadCached("app.ico");

    public Icon GetTrayIcon(TrayIconState state, bool lightTaskbar)
    {
        string variant = state switch
        {
            TrayIconState.Ethernet => "eth",
            TrayIconState.WiFi => "wifi",
            TrayIconState.Switching => "switching",
            _ => "off"
        };
        string tone = lightTaskbar ? "light" : "dark";
        return LoadCached($"tray-{variant}-{tone}.ico");
    }

    private Icon LoadCached(string fileName)
    {
        if (_cache.TryGetValue(fileName, out var existing))
        {
            return existing;
        }

        var asm = Assembly.GetExecutingAssembly();
        string resourceName = $"LANSwitch.Assets.{fileName}";
        using Stream? stream = asm.GetManifestResourceStream(resourceName);
        if (stream is null)
        {
            return SystemIcons.Application;
        }

        var icon = new Icon(stream);
        _cache[fileName] = icon;
        return icon;
    }

    public void Dispose()
    {
        foreach (var icon in _cache.Values)
        {
            icon.Dispose();
        }
        _cache.Clear();
    }
}
