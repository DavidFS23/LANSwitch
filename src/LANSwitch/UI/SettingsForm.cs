using System.Reflection;
using LANSwitch.Config;
using LANSwitch.Services;

namespace LANSwitch.UI;

public sealed class SettingsForm : Form
{
    private readonly ComboBox _pairACombo;
    private readonly ComboBox _pairBCombo;
    private readonly ComboBox _themeCombo;
    private readonly CheckBox _middleClickCheck;
    private readonly CheckBox _autoStartCheck;
    private readonly bool _initialAutoStart;

    public string? SelectedPairAGuid => (_pairACombo.SelectedItem as AdapterChoice)?.Guid;
    public string? SelectedPairBGuid => (_pairBCombo.SelectedItem as AdapterChoice)?.Guid;
    public ThemeMode SelectedTheme => (ThemeMode)_themeCombo.SelectedIndex;
    public bool MiddleClickToggle => _middleClickCheck.Checked;
    public bool AutoStartRequested => _autoStartCheck.Checked;
    public bool AutoStartChanged => _autoStartCheck.Checked != _initialAutoStart;

    public SettingsForm(
        IReadOnlyList<NetworkAdapterInfo> adapters,
        AppConfig config,
        ThemePalette palette,
        Icon appIcon)
    {
        Text = "Configuración — LANSwitch";
        Icon = appIcon;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;
        StartPosition = FormStartPosition.CenterScreen;
        AutoScaleMode = AutoScaleMode.Dpi;
        ClientSize = new Size(464, 384);
        BackColor = palette.WindowBg;
        ForeColor = palette.Foreground;
        Font = new Font("Segoe UI", 9.25f, FontStyle.Regular, GraphicsUnit.Point);

        var choices = adapters
            .Select(a => new AdapterChoice(a.Guid, $"[{a.ShortKindLabel}] {a.Name} — {a.Description}"))
            .ToList();

        var root = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            Padding = new Padding(18, 16, 18, 14),
            ColumnCount = 1,
            RowCount = 10
        };
        root.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        root.RowStyles.Add(new RowStyle(SizeType.AutoSize));      // 0: Label A
        root.RowStyles.Add(new RowStyle(SizeType.AutoSize));      // 1: Combo A
        root.RowStyles.Add(new RowStyle(SizeType.AutoSize));      // 2: Label B
        root.RowStyles.Add(new RowStyle(SizeType.AutoSize));      // 3: Combo B
        root.RowStyles.Add(new RowStyle(SizeType.AutoSize));      // 4: Label Tema
        root.RowStyles.Add(new RowStyle(SizeType.AutoSize));      // 5: Combo Tema
        root.RowStyles.Add(new RowStyle(SizeType.AutoSize));      // 6: Middle click checkbox
        root.RowStyles.Add(new RowStyle(SizeType.AutoSize));      // 7: Auto-start checkbox
        root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));  // 8: Flexible spacer
        root.RowStyles.Add(new RowStyle(SizeType.AutoSize));      // 9: Footer

        root.Controls.Add(MakeLabel("Adaptador A (principal izquierdo)", palette.Muted), 0, 0);
        _pairACombo = MakeCombo(choices, config.PairAGuid, palette);
        root.Controls.Add(_pairACombo, 0, 1);

        root.Controls.Add(MakeLabel("Adaptador B (principal derecho)", palette.Muted, topMargin: 10), 0, 2);
        _pairBCombo = MakeCombo(choices, config.PairBGuid, palette);
        root.Controls.Add(_pairBCombo, 0, 3);

        root.Controls.Add(MakeLabel("Tema de la ventana", palette.Muted, topMargin: 10), 0, 4);
        _themeCombo = new ComboBox
        {
            DropDownStyle = ComboBoxStyle.DropDownList,
            Dock = DockStyle.Top,
            Margin = new Padding(0, 4, 0, 0),
            BackColor = palette.CardBg,
            ForeColor = palette.Foreground,
            FlatStyle = FlatStyle.Flat
        };
        _themeCombo.Items.AddRange(["Automático (Windows)", "Oscuro", "Claro"]);
        _themeCombo.SelectedIndex = Math.Clamp((int)config.Theme, 0, 2);
        root.Controls.Add(_themeCombo, 0, 5);

        _middleClickCheck = new CheckBox
        {
            Text = "Clic central en el icono de bandeja para conmutar directo",
            Checked = config.MiddleClickToggle,
            AutoSize = true,
            Margin = new Padding(0, 14, 0, 4),
            ForeColor = palette.Foreground
        };
        root.Controls.Add(_middleClickCheck, 0, 6);

        _initialAutoStart = ElevationHelper.IsAutoStartEnabled();
        _autoStartCheck = new CheckBox
        {
            Text = ElevationHelper.IsElevated
                ? "Iniciar con Windows (sin avisos UAC)"
                : "Iniciar con Windows (requiere administrador)",
            Checked = _initialAutoStart,
            Enabled = ElevationHelper.IsElevated,
            AutoSize = true,
            Margin = new Padding(0, 4, 0, 0),
            ForeColor = ElevationHelper.IsElevated ? palette.Foreground : palette.Subtle
        };
        root.Controls.Add(_autoStartCheck, 0, 7);

        // Footer row: version quietly on left, Cancel / Save on right
        var footer = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 3,
            AutoSize = true,
            Margin = new Padding(0, 10, 0, 0)
        };
        footer.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        footer.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        footer.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));

        string ver = Assembly.GetExecutingAssembly().GetName().Version?.ToString(3) ?? "0.0.3";
        var verLabel = new Label
        {
            Text = $"LANSwitch v{ver}",
            AutoSize = true,
            Anchor = AnchorStyles.Left,
            ForeColor = palette.Subtle,
            Font = new Font("Segoe UI", 8.25f, FontStyle.Regular, GraphicsUnit.Point)
        };

        var cancelBtn = new Button
        {
            Text = "Cancelar",
            DialogResult = DialogResult.Cancel,
            Width = 90,
            Height = 32,
            FlatStyle = FlatStyle.Flat,
            BackColor = palette.CardBg,
            ForeColor = palette.Foreground,
            Margin = new Padding(0, 0, 8, 0)
        };
        cancelBtn.FlatAppearance.BorderColor = palette.CardBorder;

        var saveBtn = new Button
        {
            Text = "Guardar",
            Width = 90,
            Height = 32,
            FlatStyle = FlatStyle.Flat,
            BackColor = palette.AccentEthernet,
            ForeColor = palette.ButtonTextOnAccent,
            Font = new Font("Segoe UI", 9.25f, FontStyle.Bold, GraphicsUnit.Point)
        };
        saveBtn.FlatAppearance.BorderSize = 0;
        saveBtn.Click += OnSaveClick;

        footer.Controls.Add(verLabel, 0, 0);
        footer.Controls.Add(cancelBtn, 1, 0);
        footer.Controls.Add(saveBtn, 2, 0);

        root.Controls.Add(new Panel { Dock = DockStyle.Fill }, 0, 8);
        root.Controls.Add(footer, 0, 9);

        Controls.Add(root);
        AcceptButton = saveBtn;
        CancelButton = cancelBtn;

        HandleCreated += (_, _) => ThemeHelper.ApplyWindowChrome(Handle, palette.IsDark);
    }

    private void OnSaveClick(object? sender, EventArgs e)
    {
        if (SelectedPairAGuid is not null && SelectedPairBGuid is not null
            && string.Equals(SelectedPairAGuid, SelectedPairBGuid, StringComparison.OrdinalIgnoreCase))
        {
            MessageBox.Show(
                this,
                "El Adaptador A y el Adaptador B deben ser distintos.",
                "LANSwitch",
                MessageBoxButtons.OK,
                MessageBoxIcon.Warning);
            return;
        }

        DialogResult = DialogResult.OK;
        Close();
    }

    private static Label MakeLabel(string text, Color color, int topMargin = 0) => new()
    {
        Text = text,
        AutoSize = true,
        ForeColor = color,
        Margin = new Padding(0, topMargin, 0, 0)
    };

    private static ComboBox MakeCombo(List<AdapterChoice> choices, string? selectedGuid, ThemePalette palette)
    {
        var combo = new ComboBox
        {
            DropDownStyle = ComboBoxStyle.DropDownList,
            Dock = DockStyle.Top,
            Margin = new Padding(0, 4, 0, 0),
            BackColor = palette.CardBg,
            ForeColor = palette.Foreground,
            FlatStyle = FlatStyle.Flat
        };

        foreach (var c in choices)
        {
            combo.Items.Add(c);
        }

        if (!string.IsNullOrEmpty(selectedGuid))
        {
            int idx = choices.FindIndex(c => string.Equals(c.Guid, selectedGuid, StringComparison.OrdinalIgnoreCase));
            if (idx >= 0) combo.SelectedIndex = idx;
        }
        if (combo.SelectedIndex < 0 && combo.Items.Count > 0)
        {
            combo.SelectedIndex = 0;
        }
        return combo;
    }

    private sealed record AdapterChoice(string Guid, string Display)
    {
        public override string ToString() => Display;
    }
}
