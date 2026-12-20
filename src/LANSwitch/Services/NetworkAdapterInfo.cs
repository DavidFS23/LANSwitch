namespace LANSwitch.Services;

public enum AdapterKind
{
    Ethernet,
    WiFi,
    Bluetooth,
    VirtualOrVpn,
    Other
}

public sealed class NetworkAdapterInfo
{
    public required string Guid { get; init; }
    public required string Name { get; init; }
    public string Description { get; init; } = string.Empty;
    public string ProfileName { get; init; } = string.Empty;
    public AdapterKind Kind { get; init; } = AdapterKind.Other;
    public bool IsEnabled { get; init; }
    public bool IsConnected { get; init; }
    public bool IsVirtual { get; init; }
    public ulong LinkSpeedBps { get; init; }
    public int InterfaceIndex { get; init; }

    public string DisplaySubtext =>
        !string.IsNullOrWhiteSpace(ProfileName) ? ProfileName : Description;

    public string FormattedSpeed
    {
        get
        {
            if (!IsEnabled) return "Deshabilitado";
            if (!IsConnected) return "Sin enlace";
            if (LinkSpeedBps >= 1_000_000_000UL)
            {
                double gbps = LinkSpeedBps / 1_000_000_000.0;
                return gbps >= 10 ? $"{gbps:0} Gbps" : $"{gbps:0.#} Gbps";
            }
            if (LinkSpeedBps >= 1_000_000UL)
            {
                return $"{LinkSpeedBps / 1_000_000.0:0} Mbps";
            }
            if (LinkSpeedBps >= 1_000UL)
            {
                return $"{LinkSpeedBps / 1_000.0:0} Kbps";
            }
            return "Conectado";
        }
    }

    public string ShortKindLabel => Kind switch
    {
        AdapterKind.Ethernet => "ETH",
        AdapterKind.WiFi => "Wi-Fi",
        AdapterKind.Bluetooth => "BT",
        AdapterKind.VirtualOrVpn => "Virtual",
        _ => "Red"
    };
}

public enum SwitchOutcome
{
    Success,
    RequiresElevation,
    RolledBack,
    Failed
}

public sealed record SwitchResult(SwitchOutcome Outcome, string Message);
