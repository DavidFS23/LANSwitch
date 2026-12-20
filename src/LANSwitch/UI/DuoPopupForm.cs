using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Runtime.InteropServices;
using LANSwitch.Services;

namespace LANSwitch.UI;

public sealed class DuoPopupForm : Form
{
    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool SetForegroundWindow(IntPtr hWnd);

    private const int PopupWidthDip = 398;
    private const int MaxDrawerRows = 6;
    private const int DrawerRowHeightDip = 30;

    private ThemePalette _palette;
    private NetworkAdapterInfo? _pairA;
    private NetworkAdapterInfo? _pairB;
    private IReadOnlyList<NetworkAdapterInfo> _others = [];
    private bool _drawerOpen;
    private bool _isSwitching;
    private bool _isElevated;
    private string _statusMessage = string.Empty;
    private bool _statusIsError;
    private int _drawerScroll;

    private readonly ToolTip _toolTip = new() { InitialDelay = 350, ReshowDelay = 150, AutoPopDelay = 4000 };
    private HitTarget _hover = HitTarget.None;
    private Rectangle _settingsRect;
    private Rectangle _exitRect;
    private Rectangle _elevateRect;
    private Rectangle _cardARect;
    private Rectangle _cardBRect;
    private Rectangle _swapRect;
    private Rectangle _drawerHeaderRect;
    private Rectangle _drawerListRect;
    private int _anchoredBottom;
    private bool _hasAnchor;
    private bool _suppressDeactivate;

    private Font _titleFont = null!;
    private Font _cardNameFont = null!;
    private Font _cardSubFont = null!;
    private Font _cardSpeedFont = null!;
    private Font _smallFont = null!;

    public event Action<NetworkAdapterInfo>? SwitchRequested;
    public event Action? SwapRequested;
    public event Action? SettingsRequested;
    public event Action? ElevateRequested;
    public event Action? ExitRequested;

    private enum HitTarget
    {
        None,
        Settings,
        Exit,
        Elevate,
        CardA,
        CardB,
        Swap,
        DrawerHeader
    }

    public DuoPopupForm(ThemePalette initialPalette)
    {
        _palette = initialPalette;
        _isElevated = ElevationHelper.IsElevated;

        FormBorderStyle = FormBorderStyle.None;
        StartPosition = FormStartPosition.Manual;
        ShowInTaskbar = false;
        TopMost = true;
        KeyPreview = true;
        DoubleBuffered = true;
        AutoScaleMode = AutoScaleMode.None;

        SetStyle(ControlStyles.AllPaintingInWmPaint
                 | ControlStyles.UserPaint
                 | ControlStyles.OptimizedDoubleBuffer
                 | ControlStyles.ResizeRedraw, true);

        RebuildFonts();
        BackColor = _palette.WindowBg;
        ForeColor = _palette.Foreground;
        UpdatePopupHeight();
    }

    public bool SuppressDeactivate
    {
        get => _suppressDeactivate;
        set => _suppressDeactivate = value;
    }

    protected override CreateParams CreateParams
    {
        get
        {
            const int WS_EX_TOOLWINDOW = 0x00000080;
            const int CS_DROPSHADOW = 0x00020000;
            var cp = base.CreateParams;
            cp.ExStyle |= WS_EX_TOOLWINDOW;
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
        UpdatePopupHeight();
        Invalidate();
    }

    public void ApplyTheme(ThemePalette palette)
    {
        _palette = palette;
        BackColor = _palette.WindowBg;
        ForeColor = _palette.Foreground;
        if (IsHandleCreated)
        {
            ThemeHelper.ApplyWindowChrome(Handle, _palette.IsDark);
        }
        Invalidate();
    }

    public void UpdateState(
        NetworkAdapterInfo? pairA,
        NetworkAdapterInfo? pairB,
        IReadOnlyList<NetworkAdapterInfo> others,
        bool isSwitching,
        string statusMessage,
        bool statusIsError)
    {
        _pairA = pairA;
        _pairB = pairB;
        _others = others;
        _isSwitching = isSwitching;
        _statusMessage = statusMessage;
        _statusIsError = statusIsError;
        _isElevated = ElevationHelper.IsElevated;

        int maxScroll = Math.Max(0, _others.Count - MaxDrawerRows);
        if (_drawerScroll > maxScroll) _drawerScroll = maxScroll;

        UpdatePopupHeight();
        Invalidate();
    }

    public void ShowNearTray()
    {
        Point cursor = Cursor.Position;
        var screen = Screen.FromPoint(cursor);
        var wa = screen.WorkingArea;
        int margin = S(10);

        UpdatePopupHeight();

        // Anchor horizontally around cursor when near the taskbar, or flush bottom-right.
        int targetX = cursor.X >= wa.Left + wa.Width / 2
            ? Math.Min(cursor.X - Width / 2, wa.Right - Width - margin)
            : wa.Right - Width - margin;
        targetX = Math.Max(wa.Left + margin, Math.Min(targetX, wa.Right - Width - margin));

        int targetY;
        if (cursor.Y > wa.Bottom - S(120))
        {
            // Taskbar at bottom (default Windows 11)
            targetY = wa.Bottom - Height - margin;
            _anchoredBottom = wa.Bottom - margin;
        }
        else if (cursor.Y < wa.Top + S(120))
        {
            // Taskbar at top
            targetY = wa.Top + margin;
            _anchoredBottom = targetY + Height;
        }
        else
        {
            targetY = wa.Bottom - Height - margin;
            _anchoredBottom = wa.Bottom - margin;
        }

        _hasAnchor = true;
        Location = new Point(targetX, Math.Max(wa.Top + margin, targetY));

        if (!Visible)
        {
            Show();
        }
        SetForegroundWindow(Handle);
        Activate();
        BringToFront();
        Invalidate();
    }

    protected override void OnDeactivate(EventArgs e)
    {
        base.OnDeactivate(e);
        if (!_suppressDeactivate && Visible)
        {
            Hide();
        }
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        if (e.KeyCode == Keys.Escape)
        {
            Hide();
            e.Handled = true;
        }
        else if (e.KeyCode is Keys.Enter or Keys.Space && !_isSwitching)
        {
            SwapRequested?.Invoke();
            e.Handled = true;
        }
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        var target = HitTest(e.Location);
        if (target != _hover)
        {
            _hover = target;
            Cursor = target != HitTarget.None ? Cursors.Hand : Cursors.Default;
            string tip = target switch
            {
                HitTarget.Settings => LocalizationService.T("popup.tooltip.settings"),
                HitTarget.Exit => LocalizationService.T("popup.tooltip.exit"),
                HitTarget.Swap => LocalizationService.T("popup.tooltip.swap"),
                _ => string.Empty
            };
            _toolTip.SetToolTip(this, tip);
            Invalidate();
        }
    }

    protected override void OnMouseLeave(EventArgs e)
    {
        base.OnMouseLeave(e);
        if (_hover != HitTarget.None)
        {
            _hover = HitTarget.None;
            Cursor = Cursors.Default;
            _toolTip.SetToolTip(this, string.Empty);
            Invalidate();
        }
    }

    protected override void OnMouseWheel(MouseEventArgs e)
    {
        base.OnMouseWheel(e);
        if (!_drawerOpen || _others.Count <= MaxDrawerRows) return;
        int maxScroll = _others.Count - MaxDrawerRows;
        _drawerScroll = Math.Clamp(_drawerScroll + (e.Delta < 0 ? 1 : -1), 0, maxScroll);
        Invalidate(_drawerListRect);
    }

    protected override void OnMouseClick(MouseEventArgs e)
    {
        base.OnMouseClick(e);
        if (e.Button != MouseButtons.Left) return;

        switch (HitTest(e.Location))
        {
            case HitTarget.Settings:
                SettingsRequested?.Invoke();
                break;
            case HitTarget.Exit:
                ExitRequested?.Invoke();
                break;
            case HitTarget.Elevate:
                ElevateRequested?.Invoke();
                break;
            case HitTarget.CardA:
                if (!_isSwitching && _pairA is not null)
                    SwitchRequested?.Invoke(_pairA);
                break;
            case HitTarget.CardB:
                if (!_isSwitching && _pairB is not null)
                    SwitchRequested?.Invoke(_pairB);
                break;
            case HitTarget.Swap:
                if (!_isSwitching)
                    SwapRequested?.Invoke();
                break;
            case HitTarget.DrawerHeader:
                _drawerOpen = !_drawerOpen;
                _drawerScroll = 0;
                UpdatePopupHeight();
                Invalidate();
                break;
        }
    }

    private HitTarget HitTest(Point pt)
    {
        if (_settingsRect.Contains(pt)) return HitTarget.Settings;
        if (_exitRect.Contains(pt)) return HitTarget.Exit;
        if (!_isElevated && _elevateRect.Contains(pt)) return HitTarget.Elevate;
        if (_swapRect.Contains(pt)) return HitTarget.Swap;
        if (_cardARect.Contains(pt)) return HitTarget.CardA;
        if (_cardBRect.Contains(pt)) return HitTarget.CardB;
        if (_drawerHeaderRect.Contains(pt)) return HitTarget.DrawerHeader;
        return HitTarget.None;
    }

    private void RebuildFonts()
    {
        _titleFont?.Dispose();
        _cardNameFont?.Dispose();
        _cardSubFont?.Dispose();
        _cardSpeedFont?.Dispose();
        _smallFont?.Dispose();

        _titleFont = new Font("Segoe UI", 9.5f, FontStyle.Bold, GraphicsUnit.Point);
        _cardNameFont = new Font("Segoe UI", 9.5f, FontStyle.Bold, GraphicsUnit.Point);
        _cardSubFont = new Font("Segoe UI", 8.2f, FontStyle.Regular, GraphicsUnit.Point);
        _cardSpeedFont = new Font("Segoe UI", 8.2f, FontStyle.Bold, GraphicsUnit.Point);
        _smallFont = new Font("Segoe UI", 8.2f, FontStyle.Regular, GraphicsUnit.Point);
    }

    private int S(float dip) => (int)Math.Round(dip * (DeviceDpi / 96f));

    private void UpdatePopupHeight()
    {
        int pad = S(14);
        int y = pad;
        int w = S(PopupWidthDip);

        // Header row: Settings gear + Power exit button on right (Option #01)
        int headerH = S(26);
        int btnSz = S(26);
        _exitRect = new Rectangle(w - pad - btnSz, y, btnSz, btnSz);
        _settingsRect = new Rectangle(_exitRect.Left - S(4) - btnSz, y, btnSz, btnSz);
        y += headerH + S(10);

        // Optional elevation banner when launched without admin privileges
        if (!_isElevated)
        {
            int banH = S(32);
            _elevateRect = new Rectangle(pad, y, w - pad * 2, banH);
            y += banH + S(10);
        }
        else
        {
            _elevateRect = Rectangle.Empty;
        }

        // Dual cards + central swap circle (exact Dúo Hero layout)
        int cardH = S(108);
        int gap = S(8);
        int swapSize = S(34);
        int cardW = (w - pad * 2 - swapSize - gap * 2) / 2;

        _cardARect = new Rectangle(pad, y, cardW, cardH);
        _swapRect = new Rectangle(pad + cardW + gap, y + (cardH - swapSize) / 2, swapSize, swapSize);
        _cardBRect = new Rectangle(pad + cardW + gap + swapSize + gap, y, cardW, cardH);
        y += cardH + S(10);

        // Optional status / error line during switching or after failure
        if (!string.IsNullOrEmpty(_statusMessage))
        {
            y += S(22);
        }

        // Divider + collapsible protected adapters header
        y += S(8); // divider spacing
        _drawerHeaderRect = new Rectangle(pad, y, w - pad * 2, S(26));
        y += S(26);

        if (_drawerOpen && _others.Count > 0)
        {
            int visibleRows = Math.Min(MaxDrawerRows, _others.Count);
            int listH = visibleRows * S(DrawerRowHeightDip) + (visibleRows - 1) * S(4) + S(6);
            _drawerListRect = new Rectangle(pad, y + S(4), w - pad * 2, listH);
            y += listH + S(6);
        }
        else
        {
            _drawerListRect = Rectangle.Empty;
        }

        int finalH = y + pad;
        Size = new Size(w, finalH);

        if (_hasAnchor && Visible)
        {
            var wa = Screen.FromHandle(Handle).WorkingArea;
            int newTop = Math.Max(wa.Top + S(10), _anchoredBottom - finalH);
            Top = newTop;
        }
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;
        g.Clear(_palette.WindowBg);

        // Subtle outer border for sharp separation on Windows 10/11
        using (var borderPen = new Pen(_palette.CardBorder, 1f))
        {
            g.DrawRectangle(borderPen, 0, 0, Width - 1, Height - 1);
        }

        int pad = S(14);

        // 1. Header: Y-switch glyph + LANSwitch + Settings gear button
        DrawHeader(g, pad);

        // 2. Elevation banner (only when non-elevated)
        if (!_isElevated && !_elevateRect.IsEmpty)
        {
            DrawElevationBanner(g, _elevateRect);
        }

        // 3. Dual Hero Cards + central swap button
        DrawAdapterCard(g, _cardARect, _pairA, _hover == HitTarget.CardA, isLeft: true);
        DrawSwapButton(g, _swapRect, _hover == HitTarget.Swap);
        DrawAdapterCard(g, _cardBRect, _pairB, _hover == HitTarget.CardB, isLeft: false);

        // 4. Optional status feedback line
        int dividerY = _cardARect.Bottom + S(10);
        if (!string.IsNullOrEmpty(_statusMessage))
        {
            var statusRect = new Rectangle(pad, dividerY, Width - pad * 2, S(18));
            Color textColor = _statusIsError ? Color.FromArgb(248, 113, 113)
                : _isSwitching ? _palette.AccentWarning
                : _palette.Muted;
            TextRenderer.DrawText(
                g,
                _statusMessage,
                _smallFont,
                statusRect,
                textColor,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);
            dividerY += S(22);
        }

        // 5. Divider + Collapsible drawer
        using (var divPen = new Pen(_palette.Divider, 1f))
        {
            g.DrawLine(divPen, pad, dividerY + S(2), Width - pad, dividerY + S(2));
        }

        DrawDrawerHeader(g, _drawerHeaderRect);

        if (_drawerOpen && _others.Count > 0)
        {
            DrawDrawerRows(g, _drawerListRect);
        }
    }

    private void DrawHeader(Graphics g, int pad)
    {
        int iconSize = S(16);
        int iconY = pad + (S(26) - iconSize) / 2;
        DrawMiniYLogo(g, new RectangleF(pad, iconY, iconSize, iconSize));

        var titleRect = new Rectangle(pad + iconSize + S(8), pad, _settingsRect.Left - (pad + iconSize + S(16)), S(26));
        TextRenderer.DrawText(
            g,
            "LANSwitch",
            _titleFont,
            titleRect,
            _palette.Foreground,
            TextFormatFlags.Left | TextFormatFlags.VerticalCenter);

        // Clean settings gear button
        if (_hover == HitTarget.Settings)
        {
            using var path = RoundedRect(_settingsRect, S(6));
            using var bg = new SolidBrush(_palette.CardHoverBg);
            g.FillPath(bg, path);
        }
        DrawGearIcon(g, _settingsRect, _hover == HitTarget.Settings ? _palette.Foreground : _palette.Muted);

        // Power / Exit application button (Option #01)
        bool exitHover = _hover == HitTarget.Exit;
        Color danger = _palette.IsDark ? Color.FromArgb(248, 113, 113) : Color.FromArgb(220, 38, 38);
        if (exitHover)
        {
            Color dangerBg = _palette.IsDark ? Color.FromArgb(42, 248, 113, 113) : Color.FromArgb(28, 220, 38, 38);
            Color dangerBorder = _palette.IsDark ? Color.FromArgb(115, 248, 113, 113) : Color.FromArgb(95, 220, 38, 38);
            using var path = RoundedRect(_exitRect, S(6));
            using var bg = new SolidBrush(dangerBg);
            using var pen = new Pen(dangerBorder, 1f);
            g.FillPath(bg, path);
            g.DrawPath(pen, path);
        }
        DrawPowerIcon(g, _exitRect, exitHover ? danger : _palette.Muted);
    }

    private void DrawElevationBanner(Graphics g, Rectangle rect)
    {
        using var path = RoundedRect(rect, S(8));
        Color bgColor = _palette.IsDark ? Color.FromArgb(52, 42, 18) : Color.FromArgb(254, 243, 199);
        Color borderColor = _hover == HitTarget.Elevate ? _palette.AccentWarning : Color.FromArgb(140, _palette.AccentWarning);
        using (var bg = new SolidBrush(bgColor))
            g.FillPath(bg, path);
        using (var pen = new Pen(borderColor, 1f))
            g.DrawPath(pen, path);

        var textRect = new Rectangle(rect.X + S(10), rect.Y, rect.Width - S(94), rect.Height);
        TextRenderer.DrawText(
            g,
            LocalizationService.T("popup.elevation.banner"),
            _smallFont,
            textRect,
            _palette.AccentWarning,
            TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);

        var btnRect = new Rectangle(rect.Right - S(80), rect.Y + S(5), S(72), rect.Height - S(10));
        using var btnPath = RoundedRect(btnRect, S(5));
        using (var btnBg = new SolidBrush(_palette.AccentWarning))
            g.FillPath(btnBg, btnPath);
        TextRenderer.DrawText(
            g,
            LocalizationService.T("popup.elevation.button"),
            _cardSpeedFont,
            btnRect,
            _palette.IsDark ? Color.FromArgb(20, 18, 12) : Color.White,
            TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
    }

    private void DrawAdapterCard(Graphics g, Rectangle rect, NetworkAdapterInfo? adapter, bool hovered, bool isLeft)
    {
        bool isActive = adapter?.IsEnabled == true;
        Color accent = adapter?.Kind == AdapterKind.WiFi
            ? _palette.AccentWiFi
            : adapter?.Kind == AdapterKind.Ethernet
                ? _palette.AccentEthernet
                : isLeft ? _palette.AccentEthernet : _palette.AccentWiFi;

        Color bgColor = isActive
            ? (hovered ? Blend(_palette.CardActiveBg, accent, 0.08f) : Blend(_palette.CardBg, accent, _palette.IsDark ? 0.14f : 0.09f))
            : (hovered ? _palette.CardHoverBg : _palette.CardBg);

        Color borderColor = isActive
            ? accent
            : (hovered ? _palette.Muted : _palette.CardBorder);

        using (var path = RoundedRect(rect, S(11)))
        {
            using (var bg = new SolidBrush(bgColor))
                g.FillPath(bg, path);
            using (var pen = new Pen(borderColor, isActive ? 1.5f : 1f))
                g.DrawPath(pen, path);
        }

        int p = S(11);
        if (adapter is null)
        {
            TextRenderer.DrawText(
                g,
                LocalizationService.T("adapter.unconfigured"),
                _smallFont,
                rect,
                _palette.Subtle,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
            return;
        }

        // Top row: adapter icon + status dot
        DrawAdapterKindIcon(
            g,
            new RectangleF(rect.X + p, rect.Y + p, S(18), S(18)),
            adapter.Kind,
            isActive ? accent : _palette.Muted);

        Color dotColor = _isSwitching
            ? _palette.AccentWarning
            : adapter.IsConnected
                ? _palette.OkDot
                : adapter.IsEnabled
                    ? _palette.AccentWarning
                    : _palette.OffDot;

        int dotSize = S(8);
        using (var dotBrush = new SolidBrush(dotColor))
        {
            g.FillEllipse(dotBrush, rect.Right - p - dotSize, rect.Y + p + S(4), dotSize, dotSize);
        }

        // Middle: adapter name + network/hardware subtext
        var nameRect = new Rectangle(rect.X + p, rect.Y + S(38), rect.Width - p * 2, S(20));
        TextRenderer.DrawText(
            g,
            adapter.Name,
            _cardNameFont,
            nameRect,
            _palette.Foreground,
            TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);

        var subRect = new Rectangle(rect.X + p, rect.Y + S(58), rect.Width - p * 2, S(18));
        TextRenderer.DrawText(
            g,
            adapter.DisplaySubtext,
            _cardSubFont,
            subRect,
            _palette.Muted,
            TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);

        // Bottom: link speed or state label
        var speedRect = new Rectangle(rect.X + p, rect.Bottom - p - S(16), rect.Width - p * 2, S(16));
        string stateText = _isSwitching && isActive ? LocalizationService.T("adapter.state.switching") : adapter.FormattedSpeed;
        TextRenderer.DrawText(
            g,
            stateText,
            _cardSpeedFont,
            speedRect,
            isActive ? accent : _palette.Subtle,
            TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);
    }

    private void DrawSwapButton(Graphics g, Rectangle rect, bool hovered)
    {
        Color bg = _isSwitching
            ? Color.FromArgb(40, _palette.AccentWarning)
            : hovered ? _palette.CardHoverBg : _palette.CardBg;
        Color border = _isSwitching
            ? _palette.AccentWarning
            : hovered ? _palette.AccentEthernet : _palette.CardBorder;
        Color fg = _isSwitching ? _palette.AccentWarning : _palette.Foreground;

        using (var bgBrush = new SolidBrush(bg))
            g.FillEllipse(bgBrush, rect);
        using (var pen = new Pen(border, 1.2f))
            g.DrawEllipse(pen, rect);

        DrawSwapIcon(g, rect, fg);
    }

    private void DrawDrawerHeader(Graphics g, Rectangle rect)
    {
        Color fg = _hover == HitTarget.DrawerHeader ? _palette.Foreground : _palette.Muted;
        DrawLockIcon(g, new RectangleF(rect.X + S(1), rect.Y + S(6), S(12), S(13)), fg);

        string label = LocalizationService.T("popup.drawer.header", _others.Count);
        var textRect = new Rectangle(rect.X + S(19), rect.Y, rect.Width - S(36), rect.Height);
        TextRenderer.DrawText(
            g,
            label,
            _smallFont,
            textRect,
            fg,
            TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);

        float cx = rect.Right - S(10);
        float cy = rect.Y + rect.Height / 2f;
        float hw = S(4.5f);
        float hh = S(2.5f);
        using var chevPen = new Pen(fg, Math.Max(1.3f, S(1.4f)))
        {
            StartCap = LineCap.Round,
            EndCap = LineCap.Round,
            LineJoin = LineJoin.Round
        };
        if (_drawerOpen)
        {
            g.DrawLines(chevPen, new[]
            {
                new PointF(cx - hw, cy + hh),
                new PointF(cx, cy - hh),
                new PointF(cx + hw, cy + hh)
            });
        }
        else
        {
            g.DrawLines(chevPen, new[]
            {
                new PointF(cx - hw, cy - hh),
                new PointF(cx, cy + hh),
                new PointF(cx + hw, cy - hh)
            });
        }
    }

    private void DrawDrawerRows(Graphics g, Rectangle rect)
    {
        int rowH = S(DrawerRowHeightDip);
        int gap = S(4);
        int y = rect.Y + S(2);
        int end = Math.Min(_others.Count, _drawerScroll + MaxDrawerRows);

        for (int i = _drawerScroll; i < end; i++)
        {
            var ad = _others[i];
            var rowRect = new Rectangle(rect.X, y, rect.Width, rowH);
            using (var path = RoundedRect(rowRect, S(7)))
            using (var bg = new SolidBrush(_palette.CardBg))
            {
                g.FillPath(bg, path);
            }

            DrawAdapterKindIcon(
                g,
                new RectangleF(rowRect.X + S(8), rowRect.Y + S(8), S(14), S(14)),
                ad.Kind,
                ad.IsConnected ? _palette.Muted : _palette.Subtle);

            string status = ad.IsConnected
                ? LocalizationService.T("adapter.state.active")
                : ad.IsEnabled
                    ? LocalizationService.T("adapter.state.no_link")
                    : LocalizationService.T("adapter.state.off");
            Color statusColor = ad.IsConnected ? _palette.OkDot : _palette.Subtle;

            var nameRect = new Rectangle(rowRect.X + S(28), rowRect.Y, rowRect.Width - S(94), rowRect.Height);
            TextRenderer.DrawText(
                g,
                ad.Name,
                _smallFont,
                nameRect,
                _palette.Muted,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);

            var statusRect = new Rectangle(rowRect.Right - S(64), rowRect.Y, S(56), rowRect.Height);
            TextRenderer.DrawText(
                g,
                status,
                _smallFont,
                statusRect,
                statusColor,
                TextFormatFlags.Right | TextFormatFlags.VerticalCenter);

            y += rowH + gap;
        }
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

    private static void DrawAdapterKindIcon(Graphics g, RectangleF r, AdapterKind kind, Color color)
    {
        float w = Math.Max(1.4f, r.Width * 0.11f);
        using var pen = new Pen(color, w) { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round };

        if (kind == AdapterKind.WiFi)
        {
            float cx = r.X + r.Width / 2f;
            float cy = r.Y + r.Height * 0.80f;
            g.DrawArc(pen, cx - r.Width * 0.44f, cy - r.Height * 0.62f, r.Width * 0.88f, r.Height * 0.88f, 225, 90);
            g.DrawArc(pen, cx - r.Width * 0.28f, cy - r.Height * 0.40f, r.Width * 0.56f, r.Height * 0.56f, 225, 90);
            using var b = new SolidBrush(color);
            float dr = Math.Max(1.4f, r.Width * 0.09f);
            g.FillEllipse(b, cx - dr, cy - dr, dr * 2, dr * 2);
            return;
        }

        if (kind == AdapterKind.Bluetooth)
        {
            float cx = r.X + r.Width * 0.50f;
            var pts = new[]
            {
                new PointF(r.X + r.Width * 0.28f, r.Y + r.Height * 0.30f),
                new PointF(r.X + r.Width * 0.72f, r.Y + r.Height * 0.70f),
                new PointF(cx, r.Y + r.Height * 0.90f),
                new PointF(cx, r.Y + r.Height * 0.10f),
                new PointF(r.X + r.Width * 0.72f, r.Y + r.Height * 0.30f),
                new PointF(r.X + r.Width * 0.28f, r.Y + r.Height * 0.70f)
            };
            g.DrawLines(pen, pts);
            return;
        }

        if (kind == AdapterKind.VirtualOrVpn)
        {
            var shield = new[]
            {
                new PointF(r.X + r.Width * 0.50f, r.Y + r.Height * 0.10f),
                new PointF(r.X + r.Width * 0.84f, r.Y + r.Height * 0.25f),
                new PointF(r.X + r.Width * 0.78f, r.Y + r.Height * 0.62f),
                new PointF(r.X + r.Width * 0.50f, r.Y + r.Height * 0.90f),
                new PointF(r.X + r.Width * 0.22f, r.Y + r.Height * 0.62f),
                new PointF(r.X + r.Width * 0.16f, r.Y + r.Height * 0.25f)
            };
            g.DrawPolygon(pen, shield);
            return;
        }

        // Ethernet RJ45 jack outline
        var box = new RectangleF(r.X + r.Width * 0.12f, r.Y + r.Height * 0.16f, r.Width * 0.76f, r.Height * 0.56f);
        using var path = RoundedRect(Rectangle.Round(box), Math.Max(2, (int)(r.Width * 0.12f)));
        g.DrawPath(pen, path);
        float px1 = r.X + r.Width * 0.34f;
        float px2 = r.X + r.Width * 0.50f;
        float px3 = r.X + r.Width * 0.66f;
        g.DrawLine(pen, px1, r.Y + r.Height * 0.36f, px1, r.Y + r.Height * 0.50f);
        g.DrawLine(pen, px2, r.Y + r.Height * 0.36f, px2, r.Y + r.Height * 0.50f);
        g.DrawLine(pen, px3, r.Y + r.Height * 0.36f, px3, r.Y + r.Height * 0.50f);
        g.DrawLine(pen, r.X + r.Width * 0.50f, r.Y + r.Height * 0.72f, r.X + r.Width * 0.50f, r.Y + r.Height * 0.88f);
        g.DrawLine(pen, r.X + r.Width * 0.28f, r.Y + r.Height * 0.88f, r.X + r.Width * 0.72f, r.Y + r.Height * 0.88f);
    }

    private static void DrawSwapIcon(Graphics g, Rectangle rect, Color color)
    {
        float cx = rect.X + rect.Width / 2f;
        float cy = rect.Y + rect.Height / 2f;
        float hw = rect.Width * 0.24f;
        float dy = rect.Height * 0.12f;
        float head = rect.Width * 0.09f;

        using var pen = new Pen(color, Math.Max(1.4f, rect.Width * 0.055f))
        {
            StartCap = LineCap.Round,
            EndCap = LineCap.Round,
            LineJoin = LineJoin.Round
        };
        // Top arrow -> right
        g.DrawLine(pen, cx - hw, cy - dy, cx + hw, cy - dy);
        g.DrawLine(pen, cx + hw - head, cy - dy - head, cx + hw, cy - dy);
        g.DrawLine(pen, cx + hw - head, cy - dy + head, cx + hw, cy - dy);
        // Bottom arrow -> left
        g.DrawLine(pen, cx + hw, cy + dy, cx - hw, cy + dy);
        g.DrawLine(pen, cx - hw + head, cy + dy - head, cx - hw, cy + dy);
        g.DrawLine(pen, cx - hw + head, cy + dy + head, cx - hw, cy + dy);
    }

    private static void DrawGearIcon(Graphics g, Rectangle rect, Color color)
    {
        float cx = rect.X + rect.Width / 2f;
        float cy = rect.Y + rect.Height / 2f;
        float outer = rect.Width * 0.30f;
        float inner = rect.Width * 0.12f;
        float tooth = rect.Width * 0.08f;

        using var pen = new Pen(color, Math.Max(1.4f, rect.Width * 0.065f))
        {
            StartCap = LineCap.Round,
            EndCap = LineCap.Round
        };
        for (int i = 0; i < 8; i++)
        {
            double angle = i * Math.PI / 4.0;
            float x1 = cx + (float)Math.Cos(angle) * (outer - tooth * 0.6f);
            float y1 = cy + (float)Math.Sin(angle) * (outer - tooth * 0.6f);
            float x2 = cx + (float)Math.Cos(angle) * (outer + tooth * 0.45f);
            float y2 = cy + (float)Math.Sin(angle) * (outer + tooth * 0.45f);
            g.DrawLine(pen, x1, y1, x2, y2);
        }
        g.DrawEllipse(pen, cx - inner * 1.9f, cy - inner * 1.9f, inner * 3.8f, inner * 3.8f);
    }

    private static void DrawPowerIcon(Graphics g, Rectangle rect, Color color)
    {
        float cx = rect.X + rect.Width / 2f;
        float cy = rect.Y + rect.Height / 2f;
        float r = rect.Width * 0.25f;

        using var pen = new Pen(color, Math.Max(1.4f, rect.Width * 0.068f))
        {
            StartCap = LineCap.Round,
            EndCap = LineCap.Round
        };
        g.DrawArc(pen, cx - r, cy - r + rect.Height * 0.02f, r * 2f, r * 2f, -52f, 284f);
        g.DrawLine(pen, cx, cy - r - rect.Height * 0.05f, cx, cy - rect.Height * 0.02f);
    }

    private static void DrawLockIcon(Graphics g, RectangleF r, Color color)
    {
        float w = Math.Max(1.2f, r.Width * 0.11f);
        using var pen = new Pen(color, w) { StartCap = LineCap.Round, EndCap = LineCap.Round };
        g.DrawArc(pen, r.X + r.Width * 0.22f, r.Y, r.Width * 0.56f, r.Height * 0.58f, 180, 180);
        var body = new RectangleF(r.X + r.Width * 0.10f, r.Y + r.Height * 0.42f, r.Width * 0.80f, r.Height * 0.54f);
        g.DrawRectangle(pen, body.X, body.Y, body.Width, body.Height);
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

    private static Color Blend(Color baseColor, Color overlay, float amount)
    {
        int r = (int)Math.Round(baseColor.R + (overlay.R - baseColor.R) * amount);
        int g = (int)Math.Round(baseColor.G + (overlay.G - baseColor.G) * amount);
        int b = (int)Math.Round(baseColor.B + (overlay.B - baseColor.B) * amount);
        return Color.FromArgb(255, Math.Clamp(r, 0, 255), Math.Clamp(g, 0, 255), Math.Clamp(b, 0, 255));
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _toolTip.Dispose();
            _titleFont?.Dispose();
            _cardNameFont?.Dispose();
            _cardSubFont?.Dispose();
            _cardSpeedFont?.Dispose();
            _smallFont?.Dispose();
        }
        base.Dispose(disposing);
    }
}
