using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Reflection;
using LANSwitch.Config;
using LANSwitch.Services;

namespace LANSwitch.UI;

public sealed class SettingsForm : Form
{
    private const int FormWidthDip = 468;

    private readonly IReadOnlyList<NetworkAdapterInfo> _adapters;
    private readonly IReadOnlyList<LanguageOption> _languages;
    private readonly bool _initialAutoStart;
    private readonly string? _initialLanguage;
    private readonly bool _isElevated;
    private readonly string _versionText;

    private ThemePalette _palette;
    private string? _pairAGuid;
    private string? _pairBGuid;
    private ThemeMode _themeMode;
    private string? _languageCode;
    private bool _autoStart;
    private string _validationErrorKey = string.Empty;

    private HitTarget _hover = HitTarget.None;
    private bool _dragging;
    private Point _dragOffset;

    private Rectangle _headerRect;
    private Rectangle _closeRect;
    private Rectangle _pairCardRect;
    private Rectangle _dropARect;
    private Rectangle _dropBRect;
    private Rectangle _prefsCardRect;
    private Rectangle _segTrackRect;
    private Rectangle _segAutoRect;
    private Rectangle _segDarkRect;
    private Rectangle _segLightRect;
    private Rectangle _langDropRect;
    private Rectangle _rowAutoStartRect;
    private Rectangle _switchAutoStartRect;
    private Rectangle _cancelRect;
    private Rectangle _saveRect;

    private Font _titleFont = null!;
    private Font _sectionFont = null!;
    private Font _labelFont = null!;
    private Font _valueFont = null!;
    private Font _smallFont = null!;
    private Font _buttonFont = null!;
    private Font _buttonBoldFont = null!;

    private ContextMenuStrip? _activeDropMenu;

    public string? SelectedPairAGuid => _pairAGuid;
    public string? SelectedPairBGuid => _pairBGuid;
    public ThemeMode SelectedTheme => _themeMode;
    public string? SelectedLanguage => _languageCode;
    public bool AutoStartRequested => _autoStart;
    public bool AutoStartChanged => _autoStart != _initialAutoStart;

    private enum HitTarget
    {
        None,
        Close,
        DropA,
        DropB,
        SegAuto,
        SegDark,
        SegLight,
        LangDrop,
        RowAutoStart,
        Cancel,
        Save
    }

    public SettingsForm(
        IReadOnlyList<NetworkAdapterInfo> adapters,
        AppConfig config,
        ThemePalette palette,
        Icon appIcon)
    {
        _adapters = adapters;
        _languages = LocalizationService.GetAvailableLanguages();
        _palette = palette;
        _pairAGuid = config.PairAGuid;
        _pairBGuid = config.PairBGuid;
        _themeMode = config.Theme;
        _initialLanguage = config.Language;
        _languageCode = config.Language;
        _isElevated = ElevationHelper.IsElevated;
        _initialAutoStart = ElevationHelper.IsAutoStartEnabled();
        _autoStart = _initialAutoStart;
        _versionText = $"LANSwitch v{Assembly.GetExecutingAssembly().GetName().Version?.ToString(3) ?? "1.0.1"}";

        Text = LocalizationService.T("settings.window_title");
        Icon = appIcon;
        FormBorderStyle = FormBorderStyle.None;
        MaximizeBox = false;
        MinimizeBox = false;
        StartPosition = FormStartPosition.CenterScreen;
        AutoScaleMode = AutoScaleMode.None;
        DoubleBuffered = true;
        KeyPreview = true;

        SetStyle(ControlStyles.AllPaintingInWmPaint
                 | ControlStyles.UserPaint
                 | ControlStyles.OptimizedDoubleBuffer
                 | ControlStyles.ResizeRedraw, true);

        RebuildFonts();
        BackColor = _palette.WindowBg;
        ForeColor = _palette.Foreground;
        UpdateLayout();
    }

    protected override CreateParams CreateParams
    {
        get
        {
            const int CS_DROPSHADOW = 0x00020000;
            var cp = base.CreateParams;
            cp.ClassStyle |= CS_DROPSHADOW;
            return cp;
        }
    }

    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
        ThemeHelper.ApplyWindowChrome(Handle, _palette.IsDark);
    }

    protected override void OnDpiChanged(DpiChangedEventArgs e)
    {
        base.OnDpiChanged(e);
        RebuildFonts();
        UpdateLayout();
        Invalidate();
    }

    protected override void OnFormClosed(FormClosedEventArgs e)
    {
        if (DialogResult != DialogResult.OK)
        {
            // Restore original language cleanly if the user cancelled after live previewing.
            LocalizationService.SetLanguage(_initialLanguage);
        }
        base.OnFormClosed(e);
    }

    private int S(float dip) => (int)Math.Round(dip * (DeviceDpi / 96f));

    private void RebuildFonts()
    {
        _titleFont?.Dispose();
        _sectionFont?.Dispose();
        _labelFont?.Dispose();
        _valueFont?.Dispose();
        _smallFont?.Dispose();
        _buttonFont?.Dispose();
        _buttonBoldFont?.Dispose();

        _titleFont = new Font("Segoe UI", 10f, FontStyle.Bold, GraphicsUnit.Point);
        _sectionFont = new Font("Segoe UI", 8.2f, FontStyle.Bold, GraphicsUnit.Point);
        _labelFont = new Font("Segoe UI", 8.6f, FontStyle.Regular, GraphicsUnit.Point);
        _valueFont = new Font("Segoe UI", 9.0f, FontStyle.Regular, GraphicsUnit.Point);
        _smallFont = new Font("Segoe UI", 8.2f, FontStyle.Regular, GraphicsUnit.Point);
        _buttonFont = new Font("Segoe UI", 9.0f, FontStyle.Regular, GraphicsUnit.Point);
        _buttonBoldFont = new Font("Segoe UI", 9.0f, FontStyle.Bold, GraphicsUnit.Point);
    }

    private void UpdateLayout()
    {
        int pad = S(18);
        int w = S(FormWidthDip);
        int y = pad;

        // Custom header bar
        int headerH = S(30);
        _headerRect = new Rectangle(0, 0, w, pad + headerH);
        _closeRect = new Rectangle(w - pad - S(28), y + S(1), S(28), S(28));
        y += headerH + S(14);

        // Card 1: Switching pair
        int cardPad = S(14);
        int cardInnerW = w - pad * 2 - cardPad * 2;
        int pairCardH = cardPad + S(18) + S(8) + S(18) + S(4) + S(38) + S(12) + S(18) + S(4) + S(38) + cardPad;
        _pairCardRect = new Rectangle(pad, y, w - pad * 2, pairCardH);

        int innerY = y + cardPad + S(18) + S(8) + S(18) + S(4);
        _dropARect = new Rectangle(pad + cardPad, innerY, cardInnerW, S(38));
        innerY += S(38) + S(12) + S(18) + S(4);
        _dropBRect = new Rectangle(pad + cardPad, innerY, cardInnerW, S(38));
        y += pairCardH + S(12);

        // Card 2: Preferences (Theme + Language + Auto-start)
        int prefsCardH = cardPad + S(18) + S(10) + S(34) + S(15) + S(34) + S(15) + S(34) + cardPad;
        _prefsCardRect = new Rectangle(pad, y, w - pad * 2, prefsCardH);

        int prefY = y + cardPad + S(18) + S(10);
        int rightCtrlW = S(210);
        int rightCtrlX = _prefsCardRect.Right - cardPad - rightCtrlW;
        _segTrackRect = new Rectangle(rightCtrlX, prefY, rightCtrlW, S(34));
        int segPad = S(3);
        int eachW = (rightCtrlW - segPad * 2) / 3;
        _segAutoRect = new Rectangle(rightCtrlX + segPad, prefY + segPad, eachW, S(34) - segPad * 2);
        _segDarkRect = new Rectangle(_segAutoRect.Right, prefY + segPad, eachW, S(34) - segPad * 2);
        _segLightRect = new Rectangle(_segDarkRect.Right, prefY + segPad, rightCtrlX + rightCtrlW - segPad - _segDarkRect.Right, S(34) - segPad * 2);

        prefY += S(34) + S(15);
        _langDropRect = new Rectangle(rightCtrlX, prefY, rightCtrlW, S(34));

        prefY += S(34) + S(15);
        int swW = S(40);
        int swH = S(22);
        _rowAutoStartRect = new Rectangle(pad + cardPad, prefY, cardInnerW, S(34));
        _switchAutoStartRect = new Rectangle(_rowAutoStartRect.Right - swW, prefY + (S(34) - swH) / 2, swW, swH);

        y += prefsCardH + S(10);

        if (!string.IsNullOrEmpty(_validationErrorKey))
        {
            y += S(22);
        }

        // Footer: pixel-perfect aligned buttons
        y += S(6);
        int btnW = S(98);
        int btnH = S(34);
        int btnGap = S(10);
        _saveRect = new Rectangle(w - pad - btnW, y, btnW, btnH);
        _cancelRect = new Rectangle(_saveRect.Left - btnGap - btnW, y, btnW, btnH);

        y += btnH + pad;
        Size = new Size(w, y);
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        if (e.KeyCode == Keys.Escape)
        {
            DialogResult = DialogResult.Cancel;
            Close();
            e.Handled = true;
        }
        else if (e.KeyCode == Keys.Enter)
        {
            TrySave();
            e.Handled = true;
        }
    }

    protected override void OnMouseDown(MouseEventArgs e)
    {
        base.OnMouseDown(e);
        if (e.Button != MouseButtons.Left) return;

        if (_headerRect.Contains(e.Location) && !_closeRect.Contains(e.Location))
        {
            _dragging = true;
            _dragOffset = e.Location;
        }
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        if (_dragging)
        {
            Location = new Point(Left + e.X - _dragOffset.X, Top + e.Y - _dragOffset.Y);
            return;
        }

        var target = HitTest(e.Location);
        if (target != _hover)
        {
            _hover = target;
            Cursor = target != HitTarget.None ? Cursors.Hand : Cursors.Default;
            Invalidate();
        }
    }

    protected override void OnMouseUp(MouseEventArgs e)
    {
        base.OnMouseUp(e);
        _dragging = false;
    }

    protected override void OnMouseLeave(EventArgs e)
    {
        base.OnMouseLeave(e);
        if (_hover != HitTarget.None)
        {
            _hover = HitTarget.None;
            Cursor = Cursors.Default;
            Invalidate();
        }
    }

    protected override void OnMouseClick(MouseEventArgs e)
    {
        base.OnMouseClick(e);
        if (e.Button != MouseButtons.Left) return;

        switch (HitTest(e.Location))
        {
            case HitTarget.Close:
            case HitTarget.Cancel:
                DialogResult = DialogResult.Cancel;
                Close();
                break;
            case HitTarget.DropA:
                ShowAdapterDropdown(_dropARect, isSlotA: true);
                break;
            case HitTarget.DropB:
                ShowAdapterDropdown(_dropBRect, isSlotA: false);
                break;
            case HitTarget.SegAuto:
                PreviewTheme(ThemeMode.System);
                break;
            case HitTarget.SegDark:
                PreviewTheme(ThemeMode.Dark);
                break;
            case HitTarget.SegLight:
                PreviewTheme(ThemeMode.Light);
                break;
            case HitTarget.LangDrop:
                ShowLanguageDropdown(_langDropRect);
                break;
            case HitTarget.RowAutoStart:
                if (_isElevated)
                {
                    _autoStart = !_autoStart;
                    Invalidate(_rowAutoStartRect);
                }
                break;
            case HitTarget.Save:
                TrySave();
                break;
        }
    }

    private void PreviewTheme(ThemeMode mode)
    {
        _themeMode = mode;
        _palette = ThemeHelper.GetPalette(ThemeHelper.ResolveDark(mode));
        BackColor = _palette.WindowBg;
        ForeColor = _palette.Foreground;
        if (IsHandleCreated)
        {
            ThemeHelper.ApplyWindowChrome(Handle, _palette.IsDark);
        }
        Invalidate();
    }

    private void PreviewLanguage(string? code)
    {
        _languageCode = code;
        LocalizationService.SetLanguage(code);
        Text = LocalizationService.T("settings.window_title");
        Invalidate();
    }

    private void TrySave()
    {
        if (!string.IsNullOrEmpty(_pairAGuid) && !string.IsNullOrEmpty(_pairBGuid)
            && string.Equals(_pairAGuid, _pairBGuid, StringComparison.OrdinalIgnoreCase))
        {
            _validationErrorKey = "settings.validation.same_adapter";
            UpdateLayout();
            Invalidate();
            return;
        }

        DialogResult = DialogResult.OK;
        Close();
    }

    private void ShowAdapterDropdown(Rectangle anchorRect, bool isSlotA)
    {
        _activeDropMenu?.Dispose();

        var menu = CreateThemedMenu(anchorRect.Width);
        string? currentGuid = isSlotA ? _pairAGuid : _pairBGuid;
        int itemHeight = S(32);

        foreach (var ad in _adapters)
        {
            bool selected = string.Equals(ad.Guid, currentGuid, StringComparison.OrdinalIgnoreCase);
            string marker = selected ? "●  " : "    ";
            string text = $"{marker}[{ad.ShortKindLabel}] {ad.Name} — {ad.Description}";
            var item = new ToolStripMenuItem(text)
            {
                AutoSize = false,
                Size = new Size(anchorRect.Width - 2, itemHeight),
                Font = selected ? _buttonBoldFont : _smallFont,
                Padding = new Padding(8, 0, 8, 0),
                TextAlign = ContentAlignment.MiddleLeft
            };
            string capturedGuid = ad.Guid;
            item.Click += (_, _) =>
            {
                if (isSlotA) _pairAGuid = capturedGuid;
                else _pairBGuid = capturedGuid;
                _validationErrorKey = string.Empty;
                UpdateLayout();
                Invalidate();
            };
            menu.Items.Add(item);
        }

        ShowDropdownAnchored(menu, anchorRect);
    }

    private void ShowLanguageDropdown(Rectangle anchorRect)
    {
        _activeDropMenu?.Dispose();

        var menu = CreateThemedMenu(anchorRect.Width);
        int itemHeight = S(32);

        // First option: Auto (Windows)
        bool isAuto = string.IsNullOrWhiteSpace(_languageCode)
            || string.Equals(_languageCode, "auto", StringComparison.OrdinalIgnoreCase);
        var autoItem = new ToolStripMenuItem($"{(isAuto ? "●  " : "    ")}{LocalizationService.T("settings.language.auto")}")
        {
            AutoSize = false,
            Size = new Size(anchorRect.Width - 2, itemHeight),
            Font = isAuto ? _buttonBoldFont : _smallFont,
            Padding = new Padding(8, 0, 8, 0),
            TextAlign = ContentAlignment.MiddleLeft
        };
        autoItem.Click += (_, _) => PreviewLanguage(null);
        menu.Items.Add(autoItem);

        foreach (var lang in _languages)
        {
            bool selected = !isAuto && string.Equals(lang.Code, _languageCode, StringComparison.OrdinalIgnoreCase);
            var item = new ToolStripMenuItem($"{(selected ? "●  " : "    ")}{lang.NativeName}")
            {
                AutoSize = false,
                Size = new Size(anchorRect.Width - 2, itemHeight),
                Font = selected ? _buttonBoldFont : _smallFont,
                Padding = new Padding(8, 0, 8, 0),
                TextAlign = ContentAlignment.MiddleLeft
            };
            string capturedCode = lang.Code;
            item.Click += (_, _) => PreviewLanguage(capturedCode);
            menu.Items.Add(item);
        }

        ShowDropdownAnchored(menu, anchorRect);
    }

    private ContextMenuStrip CreateThemedMenu(int width)
    {
        var renderer = new ThemedMenuRenderer(_palette);
        var menu = new ContextMenuStrip
        {
            ShowImageMargin = false,
            ShowCheckMargin = false,
            Renderer = renderer,
            BackColor = _palette.WindowBg,
            ForeColor = _palette.Foreground,
            Font = _smallFont,
            Padding = new Padding(0, 4, 0, 4),
            AutoSize = true,
            MaximumSize = new Size(width, S(360))
        };
        menu.HandleCreated += (_, _) => ThemeHelper.ApplyWindowChrome(menu.Handle, _palette.IsDark);
        return menu;
    }

    private void ShowDropdownAnchored(ContextMenuStrip menu, Rectangle anchorRect)
    {
        menu.PerformLayout();
        _activeDropMenu = menu;

        Point screenPt = PointToScreen(new Point(anchorRect.Left, anchorRect.Bottom + S(4)));
        var wa = Screen.FromHandle(Handle).WorkingArea;
        if (screenPt.Y + menu.PreferredSize.Height > wa.Bottom - S(8))
        {
            screenPt = PointToScreen(new Point(anchorRect.Left, Math.Max(wa.Top + S(8), anchorRect.Top - menu.PreferredSize.Height - S(4))));
        }
        menu.Show(screenPt);
    }

    private HitTarget HitTest(Point pt)
    {
        if (_closeRect.Contains(pt)) return HitTarget.Close;
        if (_dropARect.Contains(pt)) return HitTarget.DropA;
        if (_dropBRect.Contains(pt)) return HitTarget.DropB;
        if (_segAutoRect.Contains(pt)) return HitTarget.SegAuto;
        if (_segDarkRect.Contains(pt)) return HitTarget.SegDark;
        if (_segLightRect.Contains(pt)) return HitTarget.SegLight;
        if (_langDropRect.Contains(pt)) return HitTarget.LangDrop;
        if (_isElevated && _rowAutoStartRect.Contains(pt)) return HitTarget.RowAutoStart;
        if (_cancelRect.Contains(pt)) return HitTarget.Cancel;
        if (_saveRect.Contains(pt)) return HitTarget.Save;
        return HitTarget.None;
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;
        g.Clear(_palette.WindowBg);

        using (var border = new Pen(_palette.CardBorder, 1f))
        {
            g.DrawRectangle(border, 0, 0, Width - 1, Height - 1);
        }

        int pad = S(18);
        int cardPad = S(14);

        // Header
        int logoSz = S(17);
        DrawMiniYLogo(g, new RectangleF(pad, pad + (S(30) - logoSz) / 2f, logoSz, logoSz));
        var titleRect = new Rectangle(pad + logoSz + S(10), pad, Width - pad * 2 - logoSz - S(44), S(30));
        TextRenderer.DrawText(
            g,
            LocalizationService.T("settings.title"),
            _titleFont,
            titleRect,
            _palette.Foreground,
            TextFormatFlags.Left | TextFormatFlags.VerticalCenter);

        if (_hover == HitTarget.Close)
        {
            using var path = RoundedRect(_closeRect, S(7));
            using var bg = new SolidBrush(_palette.CardHoverBg);
            g.FillPath(bg, path);
        }
        DrawCloseIcon(g, _closeRect, _hover == HitTarget.Close ? _palette.Foreground : _palette.Muted);

        // Card 1: Switching pair
        DrawSectionCard(g, _pairCardRect);
        DrawSectionHeading(
            g,
            new Rectangle(_pairCardRect.X + cardPad, _pairCardRect.Y + cardPad, _pairCardRect.Width - cardPad * 2, S(18)),
            LocalizationService.T("settings.section.pair"));

        DrawFieldLabel(g, new Rectangle(_dropARect.X, _dropARect.Y - S(22), _dropARect.Width, S(18)), LocalizationService.T("settings.adapter_a"));
        DrawAdapterSelector(g, _dropARect, FindAdapter(_pairAGuid), _hover == HitTarget.DropA, _palette.AccentEthernet);

        DrawFieldLabel(g, new Rectangle(_dropBRect.X, _dropBRect.Y - S(22), _dropBRect.Width, S(18)), LocalizationService.T("settings.adapter_b"));
        DrawAdapterSelector(g, _dropBRect, FindAdapter(_pairBGuid), _hover == HitTarget.DropB, _palette.AccentWiFi);

        // Card 2: Preferences
        DrawSectionCard(g, _prefsCardRect);
        DrawSectionHeading(
            g,
            new Rectangle(_prefsCardRect.X + cardPad, _prefsCardRect.Y + cardPad, _prefsCardRect.Width - cardPad * 2, S(18)),
            LocalizationService.T("settings.section.prefs"));

        var themeLabelRect = new Rectangle(_prefsCardRect.X + cardPad, _segTrackRect.Y, _segTrackRect.Left - (_prefsCardRect.X + cardPad) - S(10), _segTrackRect.Height);
        TextRenderer.DrawText(
            g,
            LocalizationService.T("settings.theme"),
            _valueFont,
            themeLabelRect,
            _palette.Foreground,
            TextFormatFlags.Left | TextFormatFlags.VerticalCenter);

        DrawSegmentedTheme(g);

        using (var div = new Pen(_palette.Divider, 1f))
        {
            int dy = _segTrackRect.Bottom + S(7);
            g.DrawLine(div, _rowAutoStartRect.Left, dy, _rowAutoStartRect.Right, dy);
        }

        // Language row
        var langLabelRect = new Rectangle(_prefsCardRect.X + cardPad, _langDropRect.Y, _langDropRect.Left - (_prefsCardRect.X + cardPad) - S(10), _langDropRect.Height);
        TextRenderer.DrawText(
            g,
            LocalizationService.T("settings.language"),
            _valueFont,
            langLabelRect,
            _palette.Foreground,
            TextFormatFlags.Left | TextFormatFlags.VerticalCenter);

        DrawLanguageSelector(g, _langDropRect, _hover == HitTarget.LangDrop);

        using (var div = new Pen(_palette.Divider, 1f))
        {
            int dy = _langDropRect.Bottom + S(7);
            g.DrawLine(div, _rowAutoStartRect.Left, dy, _rowAutoStartRect.Right, dy);
        }

        string autoLabel = _isElevated
            ? LocalizationService.T("settings.autostart")
            : LocalizationService.T("settings.autostart.admin");
        DrawToggleRow(
            g,
            _rowAutoStartRect,
            _switchAutoStartRect,
            autoLabel,
            _autoStart,
            enabled: _isElevated,
            hovered: _hover == HitTarget.RowAutoStart);

        // Optional validation error
        if (!string.IsNullOrEmpty(_validationErrorKey))
        {
            var errRect = new Rectangle(pad, _prefsCardRect.Bottom + S(8), Width - pad * 2, S(18));
            TextRenderer.DrawText(
                g,
                LocalizationService.T(_validationErrorKey),
                _smallFont,
                errRect,
                Color.FromArgb(248, 113, 113),
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);
        }

        // Footer
        var verRect = new Rectangle(pad, _cancelRect.Y, _cancelRect.Left - pad - S(12), _cancelRect.Height);
        TextRenderer.DrawText(
            g,
            _versionText,
            _smallFont,
            verRect,
            _palette.Subtle,
            TextFormatFlags.Left | TextFormatFlags.VerticalCenter);

        DrawActionButton(g, _cancelRect, LocalizationService.T("settings.cancel"), isPrimary: false, hovered: _hover == HitTarget.Cancel);
        DrawActionButton(g, _saveRect, LocalizationService.T("settings.save"), isPrimary: true, hovered: _hover == HitTarget.Save);
    }

    private void DrawSectionCard(Graphics g, Rectangle rect)
    {
        using var path = RoundedRect(rect, S(11));
        using var bg = new SolidBrush(_palette.CardBg);
        using var pen = new Pen(_palette.CardBorder, 1f);
        g.FillPath(bg, path);
        g.DrawPath(pen, path);
    }

    private void DrawSectionHeading(Graphics g, Rectangle rect, string text)
    {
        TextRenderer.DrawText(g, text, _sectionFont, rect, _palette.Subtle, TextFormatFlags.Left | TextFormatFlags.VerticalCenter);
    }

    private void DrawFieldLabel(Graphics g, Rectangle rect, string text)
    {
        TextRenderer.DrawText(g, text, _labelFont, rect, _palette.Muted, TextFormatFlags.Left | TextFormatFlags.VerticalCenter);
    }

    private void DrawAdapterSelector(Graphics g, Rectangle rect, NetworkAdapterInfo? adapter, bool hovered, Color accent)
    {
        Color bgColor = hovered ? _palette.CardHoverBg : _palette.WindowBg;
        Color borderColor = hovered ? accent : _palette.CardBorder;
        using (var path = RoundedRect(rect, S(8)))
        using (var bg = new SolidBrush(bgColor))
        using (var pen = new Pen(borderColor, 1f))
        {
            g.FillPath(bg, path);
            g.DrawPath(pen, path);
        }

        int badgeSize = S(8);
        using (var dot = new SolidBrush(adapter is not null ? accent : _palette.OffDot))
        {
            g.FillEllipse(dot, rect.X + S(12), rect.Y + (rect.Height - badgeSize) / 2, badgeSize, badgeSize);
        }

        string display = adapter is not null
            ? $"{adapter.Name}  ·  {adapter.Description}"
            : LocalizationService.T("adapter.select_placeholder");

        var textRect = new Rectangle(rect.X + S(28), rect.Y, rect.Width - S(58), rect.Height);
        TextRenderer.DrawText(
            g,
            display,
            _valueFont,
            textRect,
            adapter is not null ? _palette.Foreground : _palette.Subtle,
            TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);

        DrawChevronDown(g, rect.Right - S(16), rect.Y + rect.Height / 2f, _palette.Muted);
    }

    private void DrawLanguageSelector(Graphics g, Rectangle rect, bool hovered)
    {
        Color bgColor = hovered ? _palette.CardHoverBg : _palette.WindowBg;
        Color borderColor = hovered ? _palette.AccentEthernet : _palette.CardBorder;
        using (var path = RoundedRect(rect, S(8)))
        using (var bg = new SolidBrush(bgColor))
        using (var pen = new Pen(borderColor, 1f))
        {
            g.FillPath(bg, path);
            g.DrawPath(pen, path);
        }

        string display;
        if (string.IsNullOrWhiteSpace(_languageCode) || string.Equals(_languageCode, "auto", StringComparison.OrdinalIgnoreCase))
        {
            display = LocalizationService.T("settings.language.auto");
        }
        else
        {
            display = _languages.FirstOrDefault(l => string.Equals(l.Code, _languageCode, StringComparison.OrdinalIgnoreCase))?.NativeName
                ?? _languageCode;
        }

        var textRect = new Rectangle(rect.X + S(12), rect.Y, rect.Width - S(38), rect.Height);
        TextRenderer.DrawText(
            g,
            display,
            _valueFont,
            textRect,
            _palette.Foreground,
            TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);

        DrawChevronDown(g, rect.Right - S(16), rect.Y + rect.Height / 2f, _palette.Muted);
    }

    private void DrawChevronDown(Graphics g, float cx, float cy, Color color)
    {
        float hw = S(4.2f);
        float hh = S(2.3f);
        using var chevPen = new Pen(color, Math.Max(1.3f, S(1.4f)))
        {
            StartCap = LineCap.Round,
            EndCap = LineCap.Round,
            LineJoin = LineJoin.Round
        };
        g.DrawLines(chevPen, new[]
        {
            new PointF(cx - hw, cy - hh),
            new PointF(cx, cy + hh),
            new PointF(cx + hw, cy - hh)
        });
    }

    private void DrawSegmentedTheme(Graphics g)
    {
        using (var trackPath = RoundedRect(_segTrackRect, S(8)))
        using (var trackBg = new SolidBrush(_palette.WindowBg))
        using (var trackPen = new Pen(_palette.CardBorder, 1f))
        {
            g.FillPath(trackBg, trackPath);
            g.DrawPath(trackPen, trackPath);
        }

        DrawSegmentItem(g, _segAutoRect, LocalizationService.T("settings.theme.auto"), _themeMode == ThemeMode.System, _hover == HitTarget.SegAuto);
        DrawSegmentItem(g, _segDarkRect, LocalizationService.T("settings.theme.dark"), _themeMode == ThemeMode.Dark, _hover == HitTarget.SegDark);
        DrawSegmentItem(g, _segLightRect, LocalizationService.T("settings.theme.light"), _themeMode == ThemeMode.Light, _hover == HitTarget.SegLight);
    }

    private void DrawSegmentItem(Graphics g, Rectangle rect, string text, bool active, bool hovered)
    {
        if (active || hovered)
        {
            using var path = RoundedRect(rect, S(6));
            using var bg = new SolidBrush(active ? _palette.AccentEthernet : _palette.CardHoverBg);
            g.FillPath(bg, path);
        }

        TextRenderer.DrawText(
            g,
            text,
            active ? _buttonBoldFont : _smallFont,
            rect,
            active ? _palette.ButtonTextOnAccent : _palette.Muted,
            TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
    }

    private void DrawToggleRow(
        Graphics g,
        Rectangle rowRect,
        Rectangle switchRect,
        string label,
        bool isChecked,
        bool enabled,
        bool hovered)
    {
        var labelRect = new Rectangle(rowRect.X, rowRect.Y, switchRect.Left - rowRect.X - S(12), rowRect.Height);
        TextRenderer.DrawText(
            g,
            label,
            _valueFont,
            labelRect,
            enabled ? _palette.Foreground : _palette.Subtle,
            TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);

        int radius = switchRect.Height / 2;
        Color trackBg = !enabled
            ? Color.Transparent
            : isChecked ? _palette.AccentEthernet : Color.Transparent;
        Color trackBorder = !enabled
            ? _palette.CardBorder
            : isChecked ? _palette.AccentEthernet : hovered ? _palette.Foreground : _palette.Muted;

        using (var path = RoundedRect(switchRect, radius))
        {
            if (trackBg != Color.Transparent)
            {
                using var bg = new SolidBrush(trackBg);
                g.FillPath(bg, path);
            }
            using var pen = new Pen(trackBorder, 1.3f);
            g.DrawPath(pen, path);
        }

        int knobSize = switchRect.Height - S(8);
        int knobY = switchRect.Y + (switchRect.Height - knobSize) / 2;
        int knobX = isChecked
            ? switchRect.Right - knobSize - S(4)
            : switchRect.X + S(4);
        Color knobColor = !enabled
            ? _palette.Subtle
            : isChecked ? _palette.ButtonTextOnAccent : _palette.Muted;
        using (var knob = new SolidBrush(knobColor))
        {
            g.FillEllipse(knob, knobX, knobY, knobSize, knobSize);
        }
    }

    private void DrawActionButton(Graphics g, Rectangle rect, string text, bool isPrimary, bool hovered)
    {
        Color bg = isPrimary
            ? (hovered ? ControlPaint.Light(_palette.AccentEthernet, 0.12f) : _palette.AccentEthernet)
            : (hovered ? _palette.CardHoverBg : _palette.CardBg);
        Color fg = isPrimary ? _palette.ButtonTextOnAccent : _palette.Foreground;

        using (var path = RoundedRect(rect, S(8)))
        {
            using (var bgBrush = new SolidBrush(bg))
                g.FillPath(bgBrush, path);
            if (!isPrimary)
            {
                using var pen = new Pen(hovered ? _palette.Muted : _palette.CardBorder, 1f);
                g.DrawPath(pen, path);
            }
        }

        TextRenderer.DrawText(
            g,
            text,
            isPrimary ? _buttonBoldFont : _buttonFont,
            rect,
            fg,
            TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
    }

    private void DrawMiniYLogo(Graphics g, RectangleF r)
    {
        float cx = r.X + r.Width / 2f;
        float jy = r.Y + r.Height * 0.58f;
        float lx = r.X + r.Width * 0.22f;
        float rx = r.X + r.Width * 0.78f;
        float ny = r.Y + r.Height * 0.22f;
        float by = r.Y + r.Height * 0.90f;
        float w = Math.Max(1.6f, r.Width * 0.13f);

        using var pTrunk = new Pen(_palette.Foreground, w) { StartCap = LineCap.Round, EndCap = LineCap.Round };
        using var pLeft = new Pen(_palette.AccentEthernet, w) { StartCap = LineCap.Round, EndCap = LineCap.Round };
        using var pRight = new Pen(_palette.AccentWiFi, w) { StartCap = LineCap.Round, EndCap = LineCap.Round };
        g.DrawLine(pLeft, cx, jy, lx, ny);
        g.DrawLine(pRight, cx, jy, rx, ny);
        g.DrawLine(pTrunk, cx, by, cx, jy);

        float nr = w * 1.15f;
        using var bL = new SolidBrush(_palette.AccentEthernet);
        using var bR = new SolidBrush(_palette.AccentWiFi);
        g.FillEllipse(bL, lx - nr, ny - nr, nr * 2, nr * 2);
        g.FillEllipse(bR, rx - nr, ny - nr, nr * 2, nr * 2);
    }

    private static void DrawCloseIcon(Graphics g, Rectangle rect, Color color)
    {
        float cx = rect.X + rect.Width / 2f;
        float cy = rect.Y + rect.Height / 2f;
        float d = rect.Width * 0.18f;
        using var pen = new Pen(color, Math.Max(1.3f, rect.Width * 0.055f))
        {
            StartCap = LineCap.Round,
            EndCap = LineCap.Round
        };
        g.DrawLine(pen, cx - d, cy - d, cx + d, cy + d);
        g.DrawLine(pen, cx + d, cy - d, cx - d, cy + d);
    }

    private NetworkAdapterInfo? FindAdapter(string? guid)
    {
        if (string.IsNullOrWhiteSpace(guid)) return null;
        string norm = NetworkService.NormalizeGuid(guid);
        return _adapters.FirstOrDefault(a => string.Equals(a.Guid, norm, StringComparison.OrdinalIgnoreCase));
    }

    private static GraphicsPath RoundedRect(Rectangle rect, int radius)
    {
        var path = new GraphicsPath();
        int d = Math.Max(2, radius * 2);
        path.AddArc(rect.X, rect.Y, d, d, 180, 90);
        path.AddArc(rect.Right - d, rect.Y, d, d, 270, 90);
        path.AddArc(rect.Right - d, rect.Bottom - d, d, d, 0, 90);
        path.AddArc(rect.X, rect.Bottom - d, d, d, 90, 90);
        path.CloseFigure();
        return path;
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _activeDropMenu?.Dispose();
            _titleFont?.Dispose();
            _sectionFont?.Dispose();
            _labelFont?.Dispose();
            _valueFont?.Dispose();
            _smallFont?.Dispose();
            _buttonFont?.Dispose();
            _buttonBoldFont?.Dispose();
        }
        base.Dispose(disposing);
    }
}
