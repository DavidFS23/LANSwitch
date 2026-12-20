using System.Drawing.Drawing2D;
using LANSwitch.Services;

namespace LANSwitch.UI;

public sealed class ThemedMenuRenderer : ToolStripProfessionalRenderer
{
    private readonly ThemedColorTable _table;
    private ThemePalette _palette;

    public ThemedMenuRenderer(ThemePalette palette)
        : this(palette, new ThemedColorTable(palette))
    {
    }

    private ThemedMenuRenderer(ThemePalette palette, ThemedColorTable table)
        : base(table)
    {
        _palette = palette;
        _table = table;
        RoundedEdges = true;
    }

    public void UpdatePalette(ThemePalette palette)
    {
        _palette = palette;
        _table.Palette = palette;
    }

    protected override void OnRenderToolStripBackground(ToolStripRenderEventArgs e)
    {
        using var bg = new SolidBrush(_palette.WindowBg);
        e.Graphics.FillRectangle(bg, e.AffectedBounds);
    }

    protected override void OnRenderToolStripBorder(ToolStripRenderEventArgs e)
    {
        using var pen = new Pen(_palette.CardBorder, 1f);
        var rect = new Rectangle(0, 0, e.ToolStrip.Width - 1, e.ToolStrip.Height - 1);
        e.Graphics.DrawRectangle(pen, rect);
    }

    protected override void OnRenderMenuItemBackground(ToolStripItemRenderEventArgs e)
    {
        if (!e.Item.Selected || !e.Item.Enabled) return;

        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        var rect = new Rectangle(4, 1, e.Item.Width - 8, e.Item.Height - 2);
        using var path = new GraphicsPath();
        const int d = 10;
        path.AddArc(rect.X, rect.Y, d, d, 180, 90);
        path.AddArc(rect.Right - d, rect.Y, d, d, 270, 90);
        path.AddArc(rect.Right - d, rect.Bottom - d, d, d, 0, 90);
        path.AddArc(rect.X, rect.Bottom - d, d, d, 90, 90);
        path.CloseFigure();

        using var bg = new SolidBrush(_palette.CardHoverBg);
        g.FillPath(bg, path);
    }

    protected override void OnRenderSeparator(ToolStripSeparatorRenderEventArgs e)
    {
        int y = e.Item.Height / 2;
        using var pen = new Pen(_palette.Divider, 1f);
        e.Graphics.DrawLine(pen, 10, y, e.Item.Width - 10, y);
    }

    protected override void OnRenderItemText(ToolStripItemTextRenderEventArgs e)
    {
        e.TextColor = e.Item.Enabled ? _palette.Foreground : _palette.Subtle;
        base.OnRenderItemText(e);
    }

    private sealed class ThemedColorTable(ThemePalette palette) : ProfessionalColorTable
    {
        public ThemePalette Palette { get; set; } = palette;
        public override Color ToolStripDropDownBackground => Palette.WindowBg;
        public override Color MenuBorder => Palette.CardBorder;
        public override Color MenuItemSelected => Palette.CardHoverBg;
        public override Color MenuItemBorder => Color.Transparent;
        public override Color ImageMarginGradientBegin => Palette.WindowBg;
        public override Color ImageMarginGradientMiddle => Palette.WindowBg;
        public override Color ImageMarginGradientEnd => Palette.WindowBg;
        public override Color SeparatorDark => Palette.Divider;
        public override Color SeparatorLight => Color.Transparent;
    }
}
