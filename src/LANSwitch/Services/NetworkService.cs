using System.Management;

namespace LANSwitch.Services;

public sealed class NetworkService
{
    private readonly SemaphoreSlim _switchLock = new(1, 1);

    private const string StandardCimScope = @"\\.\root\StandardCimv2";
    private const string CimV2Scope = @"\\.\root\cimv2";

    public static string NormalizeGuid(string? guid) =>
        string.IsNullOrWhiteSpace(guid)
            ? string.Empty
            : guid.Trim().Trim('{', '}').ToUpperInvariant();

    public IReadOnlyList<NetworkAdapterInfo> GetAdapters()
    {
        var profilesByIndex = ReadConnectionProfiles();
        var msftByGuid = ReadMsftNetAdapters();
        var result = new List<NetworkAdapterInfo>();

        try
        {
            using var searcher = new ManagementObjectSearcher(
                CimV2Scope,
                "SELECT GUID, NetConnectionID, Name, Description, ConfigManagerErrorCode, NetEnabled, NetConnectionStatus, Speed, InterfaceIndex, PhysicalAdapter FROM Win32_NetworkAdapter WHERE NetConnectionID IS NOT NULL");

            using var collection = searcher.Get();
            foreach (ManagementBaseObject item in collection)
            {
                using (item)
                {
                    string guid = NormalizeGuid(item["GUID"]?.ToString());
                    string netConnId = item["NetConnectionID"]?.ToString()?.Trim() ?? string.Empty;
                    if (string.IsNullOrEmpty(guid) || string.IsNullOrEmpty(netConnId))
                    {
                        continue;
                    }

                    string description = item["Description"]?.ToString()?.Trim()
                        ?? item["Name"]?.ToString()?.Trim()
                        ?? string.Empty;

                    uint errCode = ToUInt32(item["ConfigManagerErrorCode"]);
                    uint connStatus = ToUInt32(item["NetConnectionStatus"]);
                    bool win32Enabled = errCode != 22;
                    bool win32Connected = item["NetEnabled"] is bool ne ? ne && connStatus == 2 : connStatus == 2;
                    int ifIndex = ToInt32(item["InterfaceIndex"]);
                    ulong speed = ToUInt64(item["Speed"]);
                    bool isVirtual = !(item["PhysicalAdapter"] is bool pa && pa);
                    int ndisMedium = 0;

                    if (msftByGuid.TryGetValue(guid, out var msft))
                    {
                        if (!string.IsNullOrWhiteSpace(msft.Description))
                        {
                            description = msft.Description;
                        }
                        win32Enabled = msft.AdminStatus != 2 && errCode != 22;
                        win32Connected = win32Enabled && (msft.MediaConnectState == 1 || msft.OperationalStatus == 1 || connStatus == 2);
                        if (msft.LinkSpeedBps > 0)
                        {
                            speed = msft.LinkSpeedBps;
                        }
                        if (msft.InterfaceIndex > 0)
                        {
                            ifIndex = msft.InterfaceIndex;
                        }
                        isVirtual = msft.Virtual || !msft.HardwareInterface;
                        ndisMedium = msft.NdisPhysicalMedium;
                    }

                    if (!win32Connected)
                    {
                        speed = 0;
                    }

                    string profileName = profilesByIndex.TryGetValue(ifIndex, out var pName) ? pName : string.Empty;
                    AdapterKind kind = ClassifyAdapter(ndisMedium, isVirtual, netConnId, description);

                    result.Add(new NetworkAdapterInfo
                    {
                        Guid = guid,
                        Name = netConnId,
                        Description = description,
                        ProfileName = win32Connected ? profileName : string.Empty,
                        Kind = kind,
                        IsEnabled = win32Enabled,
                        IsConnected = win32Connected,
                        IsVirtual = isVirtual || kind == AdapterKind.VirtualOrVpn || kind == AdapterKind.Bluetooth,
                        LinkSpeedBps = speed,
                        InterfaceIndex = ifIndex
                    });
                }
            }
        }
        catch
        {
            // Fallback to MSFT_NetAdapter alone if Win32_NetworkAdapter fails.
            foreach (var msft in msftByGuid.Values)
            {
                bool enabled = msft.AdminStatus != 2;
                bool connected = enabled && (msft.MediaConnectState == 1 || msft.OperationalStatus == 1);
                string profileName = connected && profilesByIndex.TryGetValue(msft.InterfaceIndex, out var pn) ? pn : string.Empty;
                bool isVirt = msft.Virtual || !msft.HardwareInterface;
                var kind = ClassifyAdapter(msft.NdisPhysicalMedium, isVirt, msft.Name, msft.Description);

                result.Add(new NetworkAdapterInfo
                {
                    Guid = msft.Guid,
                    Name = msft.Name,
                    Description = msft.Description,
                    ProfileName = profileName,
                    Kind = kind,
                    IsEnabled = enabled,
                    IsConnected = connected,
                    IsVirtual = isVirt || kind == AdapterKind.VirtualOrVpn || kind == AdapterKind.Bluetooth,
                    LinkSpeedBps = connected ? msft.LinkSpeedBps : 0,
                    InterfaceIndex = msft.InterfaceIndex
                });
            }
        }

        return result
            .OrderBy(a => a.Kind switch
            {
                AdapterKind.Ethernet => 0,
                AdapterKind.WiFi => 1,
                AdapterKind.Bluetooth => 2,
                AdapterKind.VirtualOrVpn => 3,
                _ => 4
            })
            .ThenBy(a => a.IsVirtual ? 1 : 0)
            .ThenBy(a => a.Name, StringComparer.CurrentCultureIgnoreCase)
            .ToList();
    }

    public static (string? PairAGuid, string? PairBGuid) SuggestDefaultPair(IReadOnlyList<NetworkAdapterInfo> adapters)
    {
        var physicalEth = adapters
            .Where(a => a.Kind == AdapterKind.Ethernet && !a.IsVirtual)
            .OrderByDescending(a => a.IsConnected)
            .ThenByDescending(a => a.IsEnabled)
            .FirstOrDefault();

        var physicalWifi = adapters
            .Where(a => a.Kind == AdapterKind.WiFi && !a.IsVirtual)
            .OrderByDescending(a => a.IsConnected)
            .ThenByDescending(a => a.IsEnabled)
            .FirstOrDefault();

        if (physicalEth is not null && physicalWifi is not null)
        {
            return (physicalEth.Guid, physicalWifi.Guid);
        }

        var fallback = adapters
            .OrderBy(a => a.IsVirtual ? 1 : 0)
            .ThenByDescending(a => a.IsConnected)
            .ThenByDescending(a => a.IsEnabled)
            .Take(2)
            .ToList();

        return (
            fallback.Count > 0 ? fallback[0].Guid : null,
            fallback.Count > 1 ? fallback[1].Guid : null
        );
    }

    public async Task<SwitchResult> SwitchExclusiveAsync(
        NetworkAdapterInfo target,
        NetworkAdapterInfo other,
        IProgress<string>? progress = null,
        CancellationToken ct = default)
    {
        if (!ElevationHelper.IsElevated)
        {
            return new SwitchResult(SwitchOutcome.RequiresElevation, LocalizationService.T("error.requires_elevation"));
        }

        if (!await _switchLock.WaitAsync(0, ct).ConfigureAwait(false))
        {
            return new SwitchResult(SwitchOutcome.Failed, LocalizationService.T("error.switch_in_progress"));
        }

        try
        {
            bool otherWasEnabled = other.IsEnabled;

            // Step 1: Completely disable the opposite adapter first for a clean cut.
            if (otherWasEnabled)
            {
                progress?.Report(LocalizationService.T("status.disabling", other.Name));
                var (disabledOk, disableErr) = SetAdapterEnabled(other.Guid, enable: false);
                if (!disabledOk)
                {
                    return new SwitchResult(SwitchOutcome.Failed, LocalizationService.T("error.disable_failed", other.Name, disableErr ?? string.Empty));
                }

                await WaitForAdminStateAsync(other.Guid, expectedEnabled: false, TimeSpan.FromSeconds(4), ct).ConfigureAwait(false);
            }

            // Step 2: Enable the target adapter.
            progress?.Report(LocalizationService.T("status.enabling", target.Name));
            var (enabledOk, enableErr) = SetAdapterEnabled(target.Guid, enable: true);
            bool targetNowEnabled = enabledOk &&
                await WaitForAdminStateAsync(target.Guid, expectedEnabled: true, TimeSpan.FromSeconds(5), ct).ConfigureAwait(false);

            if (!targetNowEnabled)
            {
                // Safe rollback so the user is never stranded without connectivity.
                if (otherWasEnabled)
                {
                    progress?.Report(LocalizationService.T("status.rolling_back", other.Name));
                    SetAdapterEnabled(other.Guid, enable: true);
                    return new SwitchResult(
                        SwitchOutcome.RolledBack,
                        LocalizationService.T("error.rolled_back", target.Name, other.Name));
                }

                return new SwitchResult(
                    SwitchOutcome.Failed,
                    LocalizationService.T("error.enable_failed", target.Name, enableErr ?? LocalizationService.T("error.state_unconfirmed")));
            }

            return new SwitchResult(SwitchOutcome.Success, LocalizationService.T("status.activated", target.Name));
        }
        catch (Exception ex)
        {
            return new SwitchResult(SwitchOutcome.Failed, LocalizationService.T("error.switch_generic", ex.Message));
        }
        finally
        {
            _switchLock.Release();
        }
    }

    private async Task<bool> WaitForAdminStateAsync(string guid, bool expectedEnabled, TimeSpan timeout, CancellationToken ct)
    {
        var deadline = DateTime.UtcNow + timeout;
        while (DateTime.UtcNow < deadline)
        {
            ct.ThrowIfCancellationRequested();
            bool? state = ReadSingleAdapterEnabled(guid);
            if (state == expectedEnabled)
            {
                return true;
            }
            await Task.Delay(150, ct).ConfigureAwait(false);
        }
        return ReadSingleAdapterEnabled(guid) == expectedEnabled;
    }

    private static bool? ReadSingleAdapterEnabled(string guid)
    {
        string braceGuid = "{" + NormalizeGuid(guid) + "}";
        try
        {
            using var searcher = new ManagementObjectSearcher(
                StandardCimScope,
                $"SELECT InterfaceAdminStatus FROM MSFT_NetAdapter WHERE InterfaceGuid = '{EscapeWql(braceGuid)}'");
            using var collection = searcher.Get();
            foreach (ManagementBaseObject obj in collection)
            {
                using (obj)
                {
                    return ToUInt32(obj["InterfaceAdminStatus"]) != 2;
                }
            }
        }
        catch
        {
            // Fall through to Win32 check.
        }

        try
        {
            using var searcher = new ManagementObjectSearcher(
                CimV2Scope,
                $"SELECT ConfigManagerErrorCode FROM Win32_NetworkAdapter WHERE GUID = '{EscapeWql(braceGuid)}'");
            using var collection = searcher.Get();
            foreach (ManagementBaseObject obj in collection)
            {
                using (obj)
                {
                    return ToUInt32(obj["ConfigManagerErrorCode"]) != 22;
                }
            }
        }
        catch
        {
            return null;
        }
        return null;
    }

    private static (bool Ok, string? Error) SetAdapterEnabled(string guid, bool enable)
    {
        string braceGuid = "{" + NormalizeGuid(guid) + "}";
        string methodName = enable ? "Enable" : "Disable";
        string? lastError = null;

        // Primary path: MSFT_NetAdapter CIM method (exact API behind Enable/Disable-NetAdapter, zero process spawn).
        try
        {
            using var searcher = new ManagementObjectSearcher(
                StandardCimScope,
                $"SELECT * FROM MSFT_NetAdapter WHERE InterfaceGuid = '{EscapeWql(braceGuid)}'");
            using var collection = searcher.Get();
            foreach (ManagementObject obj in collection)
            {
                using (obj)
                {
                    using var outParams = obj.InvokeMethod(methodName, null, null);
                    return (true, null);
                }
            }
            lastError = LocalizationService.T("error.adapter_not_found");
        }
        catch (Exception ex)
        {
            lastError = ex.Message;
        }

        // Fallback path: Win32_NetworkAdapter Enable/Disable method.
        try
        {
            using var searcher = new ManagementObjectSearcher(
                CimV2Scope,
                $"SELECT * FROM Win32_NetworkAdapter WHERE GUID = '{EscapeWql(braceGuid)}'");
            using var collection = searcher.Get();
            foreach (ManagementObject obj in collection)
            {
                using (obj)
                {
                    object? ret = obj.InvokeMethod(methodName, null);
                    if (ret is uint code && code == 0)
                    {
                        return (true, null);
                    }
                    lastError = $"Win32_NetworkAdapter.{methodName} devolvió código {ret}.";
                }
            }
        }
        catch (Exception ex)
        {
            lastError = ex.Message;
        }

        return (false, lastError);
    }

    private static Dictionary<string, MsftAdapterRow> ReadMsftNetAdapters()
    {
        var map = new Dictionary<string, MsftAdapterRow>(StringComparer.OrdinalIgnoreCase);
        try
        {
            using var searcher = new ManagementObjectSearcher(
                StandardCimScope,
                "SELECT InterfaceGuid, Name, InterfaceDescription, InterfaceAdminStatus, InterfaceOperationalStatus, MediaConnectState, NdisPhysicalMedium, Virtual, HardwareInterface, TransmitLinkSpeed, ReceiveLinkSpeed, InterfaceIndex FROM MSFT_NetAdapter WHERE Hidden = False");

            using var collection = searcher.Get();
            foreach (ManagementBaseObject item in collection)
            {
                using (item)
                {
                    string guid = NormalizeGuid(item["InterfaceGuid"]?.ToString());
                    if (string.IsNullOrEmpty(guid)) continue;

                    ulong tx = ToUInt64(item["TransmitLinkSpeed"]);
                    ulong rx = ToUInt64(item["ReceiveLinkSpeed"]);

                    map[guid] = new MsftAdapterRow
                    {
                        Guid = guid,
                        Name = item["Name"]?.ToString()?.Trim() ?? string.Empty,
                        Description = item["InterfaceDescription"]?.ToString()?.Trim() ?? string.Empty,
                        AdminStatus = ToUInt32(item["InterfaceAdminStatus"]),
                        OperationalStatus = ToUInt32(item["InterfaceOperationalStatus"]),
                        MediaConnectState = ToUInt32(item["MediaConnectState"]),
                        NdisPhysicalMedium = ToInt32(item["NdisPhysicalMedium"]),
                        Virtual = item["Virtual"] is bool v && v,
                        HardwareInterface = item["HardwareInterface"] is bool hw && hw,
                        LinkSpeedBps = Math.Max(tx, rx),
                        InterfaceIndex = ToInt32(item["InterfaceIndex"])
                    };
                }
            }
        }
        catch
        {
            // Keep map empty; Win32_NetworkAdapter still supplies basic adapter state.
        }
        return map;
    }

    private static Dictionary<int, string> ReadConnectionProfiles()
    {
        var map = new Dictionary<int, string>();
        try
        {
            using var searcher = new ManagementObjectSearcher(
                StandardCimScope,
                "SELECT InterfaceIndex, Name FROM MSFT_NetConnectionProfile");

            using var collection = searcher.Get();
            foreach (ManagementBaseObject item in collection)
            {
                using (item)
                {
                    int idx = ToInt32(item["InterfaceIndex"]);
                    string name = item["Name"]?.ToString()?.Trim() ?? string.Empty;
                    if (idx > 0 && !string.IsNullOrEmpty(name))
                    {
                        map[idx] = name;
                    }
                }
            }
        }
        catch
        {
            // Profile names are optional metadata.
        }
        return map;
    }

    private static AdapterKind ClassifyAdapter(int ndisMedium, bool isVirtual, string name, string desc)
    {
        string combined = $"{name} {desc}";

        if (ndisMedium == 10 || combined.Contains("Bluetooth", StringComparison.OrdinalIgnoreCase))
        {
            return AdapterKind.Bluetooth;
        }
        if (ndisMedium == 9 || combined.Contains("Wi-Fi", StringComparison.OrdinalIgnoreCase)
            || combined.Contains("Wireless", StringComparison.OrdinalIgnoreCase)
            || combined.Contains("802.11", StringComparison.OrdinalIgnoreCase))
        {
            return isVirtual ? AdapterKind.VirtualOrVpn : AdapterKind.WiFi;
        }
        if (isVirtual
            || combined.Contains("VPN", StringComparison.OrdinalIgnoreCase)
            || combined.Contains("TAP-", StringComparison.OrdinalIgnoreCase)
            || combined.Contains("TUN", StringComparison.OrdinalIgnoreCase)
            || combined.Contains("VirtualBox", StringComparison.OrdinalIgnoreCase)
            || combined.Contains("VMware", StringComparison.OrdinalIgnoreCase)
            || combined.Contains("Hyper-V", StringComparison.OrdinalIgnoreCase)
            || combined.Contains("Hamachi", StringComparison.OrdinalIgnoreCase)
            || combined.Contains("ZeroTier", StringComparison.OrdinalIgnoreCase)
            || combined.Contains("WireGuard", StringComparison.OrdinalIgnoreCase)
            || combined.Contains("Tailscale", StringComparison.OrdinalIgnoreCase)
            || combined.Contains("TunnelBear", StringComparison.OrdinalIgnoreCase))
        {
            return AdapterKind.VirtualOrVpn;
        }
        if (ndisMedium == 14 || combined.Contains("Ethernet", StringComparison.OrdinalIgnoreCase))
        {
            return AdapterKind.Ethernet;
        }
        return AdapterKind.Other;
    }

    private static string EscapeWql(string value) =>
        value.Replace("\\", "\\\\").Replace("'", "\\'");

    private static uint ToUInt32(object? value) =>
        value is null ? 0u : Convert.ToUInt32(value);

    private static int ToInt32(object? value) =>
        value is null ? 0 : Convert.ToInt32(value);

    private static ulong ToUInt64(object? value) =>
        value is null ? 0UL : Convert.ToUInt64(value);

    private sealed class MsftAdapterRow
    {
        public string Guid { get; init; } = string.Empty;
        public string Name { get; init; } = string.Empty;
        public string Description { get; init; } = string.Empty;
        public uint AdminStatus { get; init; }
        public uint OperationalStatus { get; init; }
        public uint MediaConnectState { get; init; }
        public int NdisPhysicalMedium { get; init; }
        public bool Virtual { get; init; }
        public bool HardwareInterface { get; init; }
        public ulong LinkSpeedBps { get; init; }
        public int InterfaceIndex { get; init; }
    }
}
