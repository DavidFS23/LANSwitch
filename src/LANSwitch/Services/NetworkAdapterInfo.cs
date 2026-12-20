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
            if (!IsEnabled) return LocalizationService.T("adapter.state.disabled");
            if (!IsConnected) return LocalizationService.T("adapter.state.no_link");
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
            return LocalizationService.T("adapter.state.connected");
        }
    }

    public string ShortKindLabel => Kind switch
    {
        AdapterKind.Ethernet => LocalizationService.T("adapter.kind.ethernet"),
        AdapterKind.WiFi => LocalizationService.T("adapter.kind.wifi"),
        AdapterKind.Bluetooth => LocalizationService.T("adapter.kind.bluetooth"),
        AdapterKind.VirtualOrVpn => LocalizationService.T("adapter.kind.virtual"),
        _ => LocalizationService.T("adapter.kind.other")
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
