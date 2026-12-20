using System.Net.NetworkInformation;
using LANSwitch.Config;
using LANSwitch.Services;
using Microsoft.Win32;

namespace LANSwitch.UI;

public sealed class TrayAppContext : ApplicationContext
{
    private readonly AppConfig _config;
    private readonly NetworkService _networkService = new();
    private readonly IconProvider _icons = new();
    private readonly NotifyIcon _notifyIcon;
    private readonly DuoPopupForm _popup;
    private readonly SynchronizationContext _uiContext;
    private readonly System.Windows.Forms.Timer _refreshDebounceTimer;
    private readonly System.Windows.Forms.Timer _postSwitchTimer;
    private readonly IpcServer _ipcServer;

    private IReadOnlyList<NetworkAdapterInfo> _adapters = [];
    private NetworkAdapterInfo? _pairA;
    private NetworkAdapterInfo? _pairB;
    private bool _isSwitching;
    private int _switchGeneration;
    private string _statusMessage = string.Empty;
    private bool _statusIsError;
    private int _postSwitchTicks;
    private ThemePalette _palette;

    public TrayAppContext(bool showPopupOnStart)
    {
        _uiContext = SynchronizationContext.Current ?? new WindowsFormsSynchronizationContext();
        _config = AppConfig.Load();
        LocalizationService.Initialize(_config.Language);
        _palette = ThemeHelper.GetPalette(ThemeHelper.ResolveDark(_config.Theme));

        _popup = new DuoPopupForm(_palette);
        _popup.SwitchRequested += adapter => _ = SwitchToAdapterAsync(adapter);
        _popup.SwapRequested += () => _ = SwapActiveAdapterAsync();
        _popup.SettingsRequested += OpenSettings;
        _popup.ElevateRequested += RestartElevated;
        _popup.ExitRequested += ExitApplication;

        _notifyIcon = new NotifyIcon
        {
            Text = "LANSwitch",
            Icon = _icons.GetTrayIcon(TrayIconState.Off, ThemeHelper.IsSystemTaskbarLight()),
            Visible = true
        };
        _notifyIcon.MouseClick += OnTrayMouseClick;

        // One-shot debounce timer for event-driven network updates (zero idle CPU).
        _refreshDebounceTimer = new System.Windows.Forms.Timer { Interval = 550 };
        _refreshDebounceTimer.Tick += (_, _) =>
        {
            _refreshDebounceTimer.Stop();
            _ = RefreshAdaptersAsync();
        };

        // Brief follow-up refreshes solely right after a switch so link speed/SSID settle.
        _postSwitchTimer = new System.Windows.Forms.Timer { Interval = 1800 };
        _postSwitchTimer.Tick += (_, _) =>
        {
            _postSwitchTicks--;
            if (_postSwitchTicks <= 0)
            {
                _postSwitchTimer.Stop();
            }
            _ = RefreshAdaptersAsync();
        };

        NetworkChange.NetworkAddressChanged += OnSystemNetworkChanged;
        NetworkChange.NetworkAvailabilityChanged += OnSystemNetworkChanged;
        SystemEvents.UserPreferenceChanged += OnUserPreferenceChanged;

        _ipcServer = new IpcServer(OnIpcSwapRequested);
        _ipcServer.Start();

        _ = InitializeAsync(showPopupOnStart);
    }

    public void RequestShowPopupFromSecondInstance()
    {
        _uiContext.Post(_ => ShowPopup(), null);
    }

    private async Task InitializeAsync(bool showPopupOnStart)
    {
        await RefreshAdaptersAsync();

        // Auto-select and save the default Ethernet/Wi-Fi pair on first launch.
        if (string.IsNullOrEmpty(_config.PairAGuid) || string.IsNullOrEmpty(_config.PairBGuid))
        {
            var (defA, defB) = NetworkService.SuggestDefaultPair(_adapters);
            _config.PairAGuid = defA;
            _config.PairBGuid = defB;
            if (defA is not null && defB is not null)
            {
                _config.Save();
            }
            ResolvePairAndUpdateUI();
        }

        if (showPopupOnStart)
        {
            ShowPopup();
        }
    }

    private void OnTrayMouseClick(object? sender, MouseEventArgs e)
    {
        if (e.Button == MouseButtons.Left)
        {
            // Left click toggles directly between Adapter A and Adapter B in 1 click.
            _ = SwapActiveAdapterAsync();
        }
        else if (e.Button == MouseButtons.Right)
        {
            // Right click opens/closes the main LANSwitch window.
            if (_popup.Visible)
            {
                _popup.Hide();
            }
            else
            {
                ShowPopup();
            }
        }
    }

    private void ShowPopup()
    {
        _ = RefreshAdaptersAsync();
        _popup.ShowNearTray();
    }

    private void OnSystemNetworkChanged(object? sender, EventArgs e)
    {
        // Marshal safely onto the UI thread without polling.
        _uiContext.Post(_ =>
        {
            _refreshDebounceTimer.Stop();
            _refreshDebounceTimer.Start();
        }, null);
    }

    private void OnUserPreferenceChanged(object sender, UserPreferenceChangedEventArgs e)
    {
        if (e.Category is UserPreferenceCategory.General or UserPreferenceCategory.Color or UserPreferenceCategory.VisualStyle)
        {
            _uiContext.Post(_ =>
            {
                _palette = ThemeHelper.GetPalette(ThemeHelper.ResolveDark(_config.Theme));
                _popup.ApplyTheme(_palette);
                UpdateTrayVisuals();
            }, null);
        }
    }

    private async Task RefreshAdaptersAsync()
    {
        try
        {
            var snapshot = await Task.Run(_networkService.GetAdapters);
            _adapters = snapshot;
            ResolvePairAndUpdateUI();
        }
        catch
        {
            // Keep previous snapshot on transient WMI hiccups.
        }
    }

    private void ResolvePairAndUpdateUI()
    {
        _pairA = FindByGuid(_config.PairAGuid);
        _pairB = FindByGuid(_config.PairBGuid);

        var others = _adapters
            .Where(a => !MatchesGuid(a, _pairA?.Guid) && !MatchesGuid(a, _pairB?.Guid))
            .ToList();

        _popup.UpdateState(_pairA, _pairB, others, _isSwitching, _statusMessage, _statusIsError);
        UpdateTrayVisuals();
    }

    private void UpdateTrayVisuals()
    {
        bool lightTaskbar = ThemeHelper.IsSystemTaskbarLight();
        TrayIconState iconState;
        string tooltip;

        if (_isSwitching)
        {
            iconState = TrayIconState.Switching;
            tooltip = LocalizationService.T("tray.switching");
        }
        else
        {
            var active = GetPrimaryActiveAdapter();
            if (active is null)
            {
                iconState = TrayIconState.Off;
                tooltip = LocalizationService.T("tray.no_connection");
            }
            else if (active.Kind == AdapterKind.WiFi)
            {
                iconState = TrayIconState.WiFi;
                tooltip = LocalizationService.T("tray.active", active.Name, active.FormattedSpeed);
            }
            else
            {
                iconState = TrayIconState.Ethernet;
                tooltip = LocalizationService.T("tray.active", active.Name, active.FormattedSpeed);
            }
        }

        // NotifyIcon.Text limit is 63 chars on Windows.
        _notifyIcon.Text = tooltip.Length > 63 ? tooltip[..63] : tooltip;
        _notifyIcon.Icon = _icons.GetTrayIcon(iconState, lightTaskbar);

        PublishIpcState(iconState);
    }

    private void PublishIpcState(TrayIconState iconState)
    {
        string state = iconState switch
        {
            TrayIconState.Ethernet => "ethernet",
            TrayIconState.WiFi => "wifi",
            TrayIconState.Switching => "switching",
            _ => "off"
        };
        var active = GetPrimaryActiveAdapter();
        _ipcServer.PublishState(IpcStateSnapshot.Create(
            state: state,
            isSwitching: _isSwitching,
            isElevated: ElevationHelper.IsElevated,
            pairConfigured: _pairA is not null && _pairB is not null,
            activeName: active?.Name,
            activeSpeed: active?.FormattedSpeed,
            pairAName: _pairA?.Name,
            pairBName: _pairB?.Name));
    }

    private void OnIpcSwapRequested(IpcServer.IpcClientSession session)
    {
        _uiContext.Post(_ => _ = HandleIpcSwapAsync(session), null);
    }

    private async Task HandleIpcSwapAsync(IpcServer.IpcClientSession session)
    {
        if (_pairA is null || _pairB is null)
        {
            session.SendError("unconfigured", LocalizationService.T("adapter.unconfigured"));
            if (!_popup.Visible)
            {
                ShowPopup();
            }
            return;
        }

        if (_isSwitching)
        {
            session.SendError("switch_in_progress", LocalizationService.T("error.switch_in_progress"));
            return;
        }

        if (!ElevationHelper.IsElevated)
        {
            session.SendError("requires_elevation", LocalizationService.T("error.requires_elevation"));
            _statusMessage = LocalizationService.T("status.click_authorize");
            _statusIsError = true;
            ResolvePairAndUpdateUI();
            if (!_popup.Visible)
            {
                ShowPopup();
            }
            return;
        }

        var target = GetSwapTarget();
        if (target is null)
        {
            session.SendError("unconfigured", LocalizationService.T("adapter.unconfigured"));
            return;
        }

        var result = await SwitchToAdapterAsync(target);
        if (result is not null && result.Outcome != SwitchOutcome.Success)
        {
            session.SendError("switch_failed", result.Message);
        }
    }

    private NetworkAdapterInfo? GetPrimaryActiveAdapter()
    {
        if (_pairA is null && _pairB is null) return null;
        if (_pairA is not null && _pairA.IsEnabled && _pairB?.IsEnabled != true) return _pairA;
        if (_pairB is not null && _pairB.IsEnabled && _pairA?.IsEnabled != true) return _pairB;
        if (_pairA?.IsConnected == true) return _pairA;
        if (_pairB?.IsConnected == true) return _pairB;
        if (_pairA?.IsEnabled == true) return _pairA;
        if (_pairB?.IsEnabled == true) return _pairB;
        return null;
    }

    private NetworkAdapterInfo? GetSwapTarget()
    {
        if (_pairA is null || _pairB is null) return null;
        var active = GetPrimaryActiveAdapter();
        if (active is null) return _pairA;
        return MatchesGuid(active, _pairA.Guid) ? _pairB : _pairA;
    }

    private async Task SwapActiveAdapterAsync()
    {
        var target = GetSwapTarget();
        if (target is not null)
        {
            await SwitchToAdapterAsync(target);
        }
        else
        {
            ShowPopup();
        }
    }

    private async Task<SwitchResult?> SwitchToAdapterAsync(NetworkAdapterInfo target)
    {
        if (_isSwitching || _pairA is null || _pairB is null) return null;

        var other = MatchesGuid(target, _pairA.Guid) ? _pairB : _pairA;

        // Avoid dropping the link unnecessarily if already exclusively enabled.
        if (target.IsEnabled && !other.IsEnabled)
        {
            _statusMessage = LocalizationService.T("status.already_active", target.Name);
            _statusIsError = false;
            ResolvePairAndUpdateUI();
            return new SwitchResult(SwitchOutcome.Success, _statusMessage);
        }

        if (!ElevationHelper.IsElevated)
        {
            _statusMessage = LocalizationService.T("status.click_authorize");
            _statusIsError = true;
            ResolvePairAndUpdateUI();
            if (!_popup.Visible)
            {
                ShowPopup();
            }
            return new SwitchResult(SwitchOutcome.RequiresElevation, LocalizationService.T("error.requires_elevation"));
        }

        int generation = ++_switchGeneration;
        _isSwitching = true;
        _statusIsError = false;
        _statusMessage = LocalizationService.T("status.preparing", target.Name);
        ResolvePairAndUpdateUI();

        // Guard against late async Progress<T> callbacks arriving after the switch already completed.
        var progress = new Progress<string>(msg =>
        {
            if (!_isSwitching || generation != _switchGeneration) return;
            _statusMessage = msg;
            ResolvePairAndUpdateUI();
        });

        SwitchResult result = await _networkService.SwitchExclusiveAsync(target, other, progress);

        _switchGeneration++;
        _isSwitching = false;
        if (result.Outcome == SwitchOutcome.Success)
        {
            _statusMessage = string.Empty;
            _statusIsError = false;
            _postSwitchTicks = 3;
            _postSwitchTimer.Stop();
            _postSwitchTimer.Start();
        }
        else
        {
            _statusMessage = result.Message;
            _statusIsError = true;
        }

        await RefreshAdaptersAsync();
        return result;
    }

    private void OpenSettings()
    {
        _popup.SuppressDeactivate = true;
        try
        {
            using var dlg = new SettingsForm(_adapters, _config, _palette, _icons.GetAppIcon());
            var dr = dlg.ShowDialog(_popup.Visible ? _popup : null);
            if (dr == DialogResult.OK)
            {
                _config.PairAGuid = dlg.SelectedPairAGuid;
                _config.PairBGuid = dlg.SelectedPairBGuid;
                _config.Theme = dlg.SelectedTheme;
                _config.Language = dlg.SelectedLanguage;
                _config.Save();

                LocalizationService.SetLanguage(_config.Language);

                if (dlg.AutoStartChanged)
                {
                    var (ok, err) = ElevationHelper.SetAutoStart(dlg.AutoStartRequested);
                    if (!ok && !string.IsNullOrEmpty(err))
                    {
                        MessageBox.Show(err, "LANSwitch", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    }
                }

                _palette = ThemeHelper.GetPalette(ThemeHelper.ResolveDark(_config.Theme));
                _popup.ApplyTheme(_palette);
                _statusMessage = string.Empty;
                _statusIsError = false;
                ResolvePairAndUpdateUI();
            }
        }
        finally
        {
            _popup.SuppressDeactivate = false;
        }
    }

    private void RestartElevated()
    {
        _popup.SuppressDeactivate = true;
        bool started = ElevationHelper.RelaunchElevated(openPopup: true);
        _popup.SuppressDeactivate = false;
        if (started)
        {
            ExitApplication();
        }
    }

    private NetworkAdapterInfo? FindByGuid(string? guid)
    {
        if (string.IsNullOrWhiteSpace(guid)) return null;
        string norm = NetworkService.NormalizeGuid(guid);
        return _adapters.FirstOrDefault(a => string.Equals(a.Guid, norm, StringComparison.OrdinalIgnoreCase));
    }

    private static bool MatchesGuid(NetworkAdapterInfo? adapter, string? guid) =>
        adapter is not null && !string.IsNullOrWhiteSpace(guid)
        && string.Equals(adapter.Guid, NetworkService.NormalizeGuid(guid), StringComparison.OrdinalIgnoreCase);

    private void ExitApplication()
    {
        _refreshDebounceTimer.Stop();
        _postSwitchTimer.Stop();
        _notifyIcon.Visible = false;
        _popup.Hide();
        ExitThread();
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            NetworkChange.NetworkAddressChanged -= OnSystemNetworkChanged;
            NetworkChange.NetworkAvailabilityChanged -= OnSystemNetworkChanged;
            SystemEvents.UserPreferenceChanged -= OnUserPreferenceChanged;

            _refreshDebounceTimer.Dispose();
            _postSwitchTimer.Dispose();
            _ipcServer.Dispose();
            _popup.Dispose();
            _notifyIcon.Dispose();
            _icons.Dispose();
        }
        base.Dispose(disposing);
    }
}
