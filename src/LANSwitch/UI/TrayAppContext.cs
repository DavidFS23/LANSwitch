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
    private readonly ContextMenuStrip _menu;
    private readonly ToolStripMenuItem _quickSwapMenuItem;
    private readonly ToolStripMenuItem _elevateMenuItem;
    private readonly DuoPopupForm _popup;
    private readonly SynchronizationContext _uiContext;
    private readonly System.Windows.Forms.Timer _refreshDebounceTimer;
    private readonly System.Windows.Forms.Timer _postSwitchTimer;

    private IReadOnlyList<NetworkAdapterInfo> _adapters = [];
    private NetworkAdapterInfo? _pairA;
    private NetworkAdapterInfo? _pairB;
    private bool _isSwitching;
    private string _statusMessage = string.Empty;
    private bool _statusIsError;
    private int _postSwitchTicks;
    private ThemePalette _palette;

    public TrayAppContext(bool showPopupOnStart)
    {
        _uiContext = SynchronizationContext.Current ?? new WindowsFormsSynchronizationContext();
        _config = AppConfig.Load();
        _palette = ThemeHelper.GetPalette(ThemeHelper.ResolveDark(_config.Theme));

        _popup = new DuoPopupForm(_palette);
        _popup.SwitchRequested += adapter => _ = SwitchToAdapterAsync(adapter);
        _popup.SwapRequested += () => _ = SwapActiveAdapterAsync();
        _popup.SettingsRequested += OpenSettings;
        _popup.ElevateRequested += RestartElevated;

        _menu = new ContextMenuStrip();
        _quickSwapMenuItem = new ToolStripMenuItem("Cambiar adaptador", null, (_, _) => _ = SwapActiveAdapterAsync())
        {
            Font = new Font(_menu.Font, FontStyle.Bold)
        };
        var openItem = new ToolStripMenuItem("Abrir LANSwitch", null, (_, _) => ShowPopup());
        var settingsItem = new ToolStripMenuItem("Configuración…", null, (_, _) => OpenSettings());
        _elevateMenuItem = new ToolStripMenuItem("Reiniciar como administrador", null, (_, _) => RestartElevated())
        {
            Visible = !ElevationHelper.IsElevated
        };
        var exitItem = new ToolStripMenuItem("Salir", null, (_, _) => ExitApplication());

        _menu.Items.AddRange(new ToolStripItem[]
        {
            _quickSwapMenuItem,
            new ToolStripSeparator(),
            openItem,
            settingsItem,
            _elevateMenuItem,
            new ToolStripSeparator(),
            exitItem
        });

        _notifyIcon = new NotifyIcon
        {
            Text = "LANSwitch",
            Icon = _icons.GetTrayIcon(TrayIconState.Off, ThemeHelper.IsSystemTaskbarLight()),
            ContextMenuStrip = _menu,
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
            if (_popup.Visible)
            {
                _popup.Hide();
            }
            else
            {
                ShowPopup();
            }
        }
        else if (e.Button == MouseButtons.Middle && _config.MiddleClickToggle)
        {
            _ = SwapActiveAdapterAsync();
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

        _elevateMenuItem.Visible = !ElevationHelper.IsElevated;

        var swapTarget = GetSwapTarget();
        _quickSwapMenuItem.Text = swapTarget is not null
            ? $"Cambiar a {swapTarget.Name}"
            : "Cambiar adaptador";
        _quickSwapMenuItem.Enabled = !_isSwitching && _pairA is not null && _pairB is not null;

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
            tooltip = "LANSwitch — Conmutando…";
        }
        else
        {
            var active = GetPrimaryActiveAdapter();
            if (active is null)
            {
                iconState = TrayIconState.Off;
                tooltip = "LANSwitch — Sin conexión del par";
            }
            else if (active.Kind == AdapterKind.WiFi)
            {
                iconState = TrayIconState.WiFi;
                tooltip = $"LANSwitch — {active.Name} ({active.FormattedSpeed})";
            }
            else
            {
                iconState = TrayIconState.Ethernet;
                tooltip = $"LANSwitch — {active.Name} ({active.FormattedSpeed})";
            }
        }

        // NotifyIcon.Text limit is 63 chars on Windows.
        _notifyIcon.Text = tooltip.Length > 63 ? tooltip[..63] : tooltip;
        _notifyIcon.Icon = _icons.GetTrayIcon(iconState, lightTaskbar);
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

    private async Task SwitchToAdapterAsync(NetworkAdapterInfo target)
    {
        if (_isSwitching || _pairA is null || _pairB is null) return;

        var other = MatchesGuid(target, _pairA.Guid) ? _pairB : _pairA;

        // Avoid dropping the link unnecessarily if already exclusively enabled.
        if (target.IsEnabled && !other.IsEnabled)
        {
            _statusMessage = $"{target.Name} ya está activo";
            _statusIsError = false;
            ResolvePairAndUpdateUI();
            return;
        }

        if (!ElevationHelper.IsElevated)
        {
            _statusMessage = "Pulsa «Autorizar» para activar el cambio.";
            _statusIsError = true;
            ResolvePairAndUpdateUI();
            if (!_popup.Visible)
            {
                ShowPopup();
            }
            return;
        }

        _isSwitching = true;
        _statusIsError = false;
        _statusMessage = $"Preparando cambio a {target.Name}…";
        ResolvePairAndUpdateUI();

        var progress = new Progress<string>(msg =>
        {
            _statusMessage = msg;
            ResolvePairAndUpdateUI();
        });

        SwitchResult result = await _networkService.SwitchExclusiveAsync(target, other, progress);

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
                _config.MiddleClickToggle = dlg.MiddleClickToggle;
                _config.Save();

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
            _popup.Dispose();
            _notifyIcon.Dispose();
            _menu.Dispose();
            _icons.Dispose();
        }
        base.Dispose(disposing);
    }
}
