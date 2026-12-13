using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;
using System.Text.Json;
using Microsoft.Win32;

namespace BatteryWidget;

internal static class Program
{
    [STAThread]
    private static void Main()
    {
        ApplicationConfiguration.Initialize();
        Application.Run(new WidgetContext());
    }
}

internal sealed class WidgetSettings
{
    public int Width { get; set; } = 128;
    public int Height { get; set; } = 64;
    public int MarginRight { get; set; } = 14;
    public int MarginBottom { get; set; } = 14;
    public string BorderColor { get; set; } = "#4CAF50";
    public int BorderWidth { get; set; } = 2;
    public string ImageFull { get; set; } = "";
    public string ImageHigh { get; set; } = "";
    public string ImageMedium { get; set; } = "";
    public string ImageLow { get; set; } = "";
    public int HighThreshold { get; set; } = 70;
    public int MediumThreshold { get; set; } = 30;
    public int LowThreshold { get; set; } = 10;
    public bool ShowBattery { get; set; } = true;
    public bool ShowClock { get; set; } = true;
    public bool ShowMemory { get; set; } = true;

    public static string FilePath => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "BatteryWidget", "settings.json");

    public static WidgetSettings Load()
    {
        try
        {
            if (File.Exists(FilePath)) return JsonSerializer.Deserialize<WidgetSettings>(File.ReadAllText(FilePath)) ?? new();
        }
        catch { }
        return new();
    }

    public void Save()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(FilePath)!);
        File.WriteAllText(FilePath, JsonSerializer.Serialize(this, new JsonSerializerOptions { WriteIndented = true }));
    }

    public string ImageFor(int percent) => percent <= LowThreshold ? ImageLow : percent <= MediumThreshold ? ImageMedium : percent <= HighThreshold ? ImageHigh : ImageFull;
}

internal sealed class WidgetContext : ApplicationContext
{
    private readonly BatteryForm _widget;
    private readonly NotifyIcon _tray;
    private readonly ToolStripMenuItem _startupItem;
    private readonly System.Windows.Forms.Timer _timer;
    private SettingsForm? _settings;
    private bool _allowClose;

    public WidgetContext()
    {
        _widget = new BatteryForm();
        _widget.OpenSettingsRequested += (_, _) => OpenSettings();
        _widget.Show();
        _widget.FormClosing += (_, e) =>
        {
            if (!_allowClose) { e.Cancel = true; _widget.Hide(); }
        };

        var menu = new ContextMenuStrip();
        menu.Items.Add("Abrir aplicación", null, (_, _) => OpenSettings());
        menu.Items.Add("Mostrar widget", null, (_, _) => ShowWidget());
        menu.Items.Add("Ocultar widget", null, (_, _) => _widget.Hide());
        menu.Items.Add(new ToolStripSeparator());
        _startupItem = new ToolStripMenuItem("Iniciar con Windows", null, ToggleStartup);
        menu.Items.Add(_startupItem);
        menu.Items.Add("Salir", null, (_, _) => Exit());

        _tray = new NotifyIcon { Text = "Battery Widget", Icon = SystemIcons.Information, ContextMenuStrip = menu, Visible = true };
        _tray.DoubleClick += (_, _) => OpenSettings();
        UpdateStartupMenu();

        _timer = new System.Windows.Forms.Timer { Interval = 5000 };
        _timer.Tick += (_, _) => _widget.RefreshBattery();
        _timer.Start();
    }

    private void OpenSettings()
    {
        if (_settings is null || _settings.IsDisposed)
        {
            _settings = new SettingsForm(_widget.Settings);
            _settings.SettingsChanged += (_, _) => _widget.ApplySettings();
        }
        _settings.Show();
        _settings.WindowState = FormWindowState.Normal;
        _settings.Activate();
    }

    private void ShowWidget() { _widget.Show(); _widget.Activate(); }

    private void ToggleStartup(object? sender, EventArgs e)
    {
        using var key = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Run", true);
        if (key is null) return;
        const string name = "BatteryWidget";
        if (key.GetValue(name) is null) key.SetValue(name, $"\"{Application.ExecutablePath}\"");
        else key.DeleteValue(name, false);
        UpdateStartupMenu();
    }

    private void UpdateStartupMenu()
    {
        using var key = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Run");
        _startupItem.Checked = key?.GetValue("BatteryWidget") is not null;
    }

    private void Exit()
    {
        _timer.Stop(); _tray.Visible = false; _tray.Dispose(); _allowClose = true;
        _settings?.Close(); _widget.Close(); ExitThread();
    }
}

internal sealed class SettingsForm : Form
{
    private readonly WidgetSettings _settings;
    public event EventHandler? SettingsChanged;
    private readonly NumericUpDown _width = Number(60, 400);
    private readonly NumericUpDown _height = Number(36, 240);
    private readonly NumericUpDown _right = Number(0, 1000);
    private readonly NumericUpDown _bottom = Number(0, 1000);
    private readonly NumericUpDown _borderWidth = Number(0, 12);
    private readonly CheckBox _showBattery = new() { Text = "Activada", AutoSize = true };
    private readonly CheckBox _showClock = new() { Text = "Activada", AutoSize = true };
    private readonly CheckBox _showMemory = new() { Text = "Activada", AutoSize = true };
    private readonly Button _borderColor = new() { Text = "Elegir color…", AutoSize = true };
    private readonly (string Name, Func<string> Get, Action<string> Set)[] _imageSlots;

    public SettingsForm(WidgetSettings settings)
    {
        _settings = settings;
        Text = "Battery Widget — Ajustes"; FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false; MinimizeBox = false; ShowInTaskbar = true; StartPosition = FormStartPosition.CenterScreen;
        ClientSize = new Size(480, 520); Font = new Font("Segoe UI", 9);
        _imageSlots = [
            (">70%", () => _settings.ImageFull, v => _settings.ImageFull = v),
            ("31–70%", () => _settings.ImageHigh, v => _settings.ImageHigh = v),
            ("11–30%", () => _settings.ImageMedium, v => _settings.ImageMedium = v),
            ("≤10%", () => _settings.ImageLow, v => _settings.ImageLow = v)];

        var layout = new TableLayoutPanel { Dock = DockStyle.Fill, Padding = new Padding(16), ColumnCount = 2, RowCount = 0, AutoScroll = true };
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 48)); layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 52));
        Controls.Add(layout);
        AddRow(layout, "Mostrar porcentaje de batería", _showBattery);
        AddRow(layout, "Mostrar hora", _showClock);
        AddRow(layout, "Mostrar uso de memoria RAM", _showMemory);
        AddRow(layout, "Ancho del widget (px)", _width);
        AddRow(layout, "Alto del widget (px)", _height);
        AddRow(layout, "Margen desde la derecha (px)", _right);
        AddRow(layout, "Margen desde abajo (px)", _bottom);
        AddRow(layout, "Grosor del borde (px)", _borderWidth);
        AddRow(layout, "Color del borde", _borderColor);
        _borderColor.Click += (_, _) =>
        {
            using var dialog = new ColorDialog { Color = ParseColor(_settings.BorderColor), FullOpen = true };
            if (dialog.ShowDialog(this) == DialogResult.OK) { _settings.BorderColor = ColorTranslator.ToHtml(dialog.Color); _borderColor.BackColor = dialog.Color; SaveAndNotify(); }
        };
        foreach (var slot in _imageSlots) AddRow(layout, $"Imagen para {slot.Name}", ImagePicker(slot));
        LoadValues();
        _showBattery.CheckedChanged += (_, _) => ToggleChanged(_showBattery);
        _showClock.CheckedChanged += (_, _) => ToggleChanged(_showClock);
        _showMemory.CheckedChanged += (_, _) => ToggleChanged(_showMemory);
        foreach (var control in new[] { _width, _height, _right, _bottom, _borderWidth })
            control.ValueChanged += (_, _) => { ReadValues(); SaveAndNotify(); };
    }

    private Control ImagePicker((string Name, Func<string> Get, Action<string> Set) slot)
    {
        var panel = new FlowLayoutPanel { AutoSize = true, WrapContents = false };
        var label = new Label { AutoSize = true, MaximumSize = new Size(180, 0), Text = Path.GetFileName(slot.Get()) is { Length: > 0 } name ? name : "(sin imagen)", Padding = new Padding(0, 7, 0, 0) };
        var button = new Button { Text = "Elegir…", AutoSize = true };
        button.Click += (_, _) =>
        {
            using var dialog = new OpenFileDialog { Filter = "Imágenes|*.png;*.jpg;*.jpeg;*.bmp;*.gif;*.ico|Todos los archivos|*.*", Title = $"Imagen para {slot.Name}" };
            if (dialog.ShowDialog(this) == DialogResult.OK) { slot.Set(dialog.FileName); label.Text = Path.GetFileName(dialog.FileName); SaveAndNotify(); }
        };
        var clear = new Button { Text = "×", AutoSize = true };
        clear.Click += (_, _) => { slot.Set(""); label.Text = "(sin imagen)"; SaveAndNotify(); };
        panel.Controls.Add(label); panel.Controls.Add(button); panel.Controls.Add(clear); return panel;
    }

    private void LoadValues()
    {
        _width.Value = Clamp(_settings.Width, _width); _height.Value = Clamp(_settings.Height, _height);
        _right.Value = Clamp(_settings.MarginRight, _right); _bottom.Value = Clamp(_settings.MarginBottom, _bottom);
        _borderWidth.Value = Clamp(_settings.BorderWidth, _borderWidth); _borderColor.BackColor = ParseColor(_settings.BorderColor);
        _showBattery.Checked = _settings.ShowBattery;
        _showClock.Checked = _settings.ShowClock;
        _showMemory.Checked = _settings.ShowMemory;
        UpdateToggleLabel(_showBattery);
        UpdateToggleLabel(_showClock);
        UpdateToggleLabel(_showMemory);
    }

    private void ReadValues()
    {
        _settings.Width = (int)_width.Value; _settings.Height = (int)_height.Value;
        _settings.MarginRight = (int)_right.Value; _settings.MarginBottom = (int)_bottom.Value;
        _settings.BorderWidth = (int)_borderWidth.Value;
        _settings.ShowBattery = _showBattery.Checked;
        _settings.ShowClock = _showClock.Checked;
        _settings.ShowMemory = _showMemory.Checked;
    }

    private void SaveAndNotify() { ReadValues(); _settings.Save(); SettingsChanged?.Invoke(this, EventArgs.Empty); }
    private void ToggleChanged(CheckBox toggle) { UpdateToggleLabel(toggle); SaveAndNotify(); }
    private static void UpdateToggleLabel(CheckBox toggle) => toggle.Text = toggle.Checked ? "Activada" : "Desactivada";
    private static NumericUpDown Number(int min, int max) => new() { Minimum = min, Maximum = max, Width = 100 };
    private static decimal Clamp(int value, NumericUpDown field) => Math.Clamp(value, (int)field.Minimum, (int)field.Maximum);
    private static Color ParseColor(string value) { try { return ColorTranslator.FromHtml(value); } catch { return Color.LimeGreen; } }
    private static void AddRow(TableLayoutPanel layout, string text, Control control)
    {
        var row = layout.RowCount; layout.RowCount++;
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        layout.Controls.Add(new Label { Text = text, AutoSize = true, Anchor = AnchorStyles.Left, Padding = new Padding(0, 7, 0, 4) }, 0, row);
        control.Anchor = AnchorStyles.Left; layout.Controls.Add(control, 1, row);
    }
}

internal sealed class BatteryForm : Form
{
    private readonly System.Windows.Forms.Timer _hoverTimer = new() { Interval = 1200 };
    private readonly ToolTip _tip = new() { ShowAlways = true, InitialDelay = 250, ReshowDelay = 100 };
    private Image? _batteryImage;
    private int _percent = -1;
    private int _memoryPercent = -1;
    private bool _charging, _hasBattery, _pointerOver;
    public WidgetSettings Settings { get; } = WidgetSettings.Load();
    public event EventHandler? OpenSettingsRequested;

    public BatteryForm()
    {
        FormBorderStyle = FormBorderStyle.None; ShowInTaskbar = false; TopMost = true; StartPosition = FormStartPosition.Manual;
        Size = new Size(Settings.Width, Settings.Height); BackColor = Color.Magenta; TransparencyKey = Color.Magenta;
        DoubleBuffered = true; SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer, true);
        _hoverTimer.Tick += (_, _) => { _hoverTimer.Stop(); ShowEstimate(); };
        MouseEnter += (_, _) => { _pointerOver = true; _hoverTimer.Start(); };
        MouseLeave += (_, _) => { _pointerOver = false; _hoverTimer.Stop(); _tip.Hide(this); };
        MouseDown += (_, e) =>
        {
            if (e.Button == MouseButtons.Right) { OpenSettingsRequested?.Invoke(this, EventArgs.Empty); return; }
            if (e.Button == MouseButtons.Left) DragWindow();
        };
        ApplySettings(); RefreshBattery();
    }

    protected override bool ShowWithoutActivation => true;
    protected override CreateParams CreateParams
    {
        get { var cp = base.CreateParams; cp.ExStyle |= 0x00000080 | 0x08000000; return cp; }
    }

    protected override void OnShown(EventArgs e) { base.OnShown(e); PlaceAtBottomRight(); EnsureTopmost(); }

    protected override void OnVisibleChanged(EventArgs e)
    {
        base.OnVisibleChanged(e);
        if (Visible && IsHandleCreated) EnsureTopmost();
    }

    public void EnsureTopmost()
    {
        if (IsHandleCreated && Visible)
            SetWindowPos(Handle, HwndTopmost, 0, 0, 0, 0, SwpNoMove | SwpNoSize | SwpNoActivate | SwpNoOwnerZOrder | SwpShowWindow);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e); e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
        using var shadow = new SolidBrush(Color.FromArgb(110, 0, 0, 0));
        using var fill = new SolidBrush(Color.FromArgb(235, 27, 30, 36));
        using var border = new Pen(ParseColor(Settings.BorderColor), Settings.BorderWidth);
        using var path = RoundedRect(new Rectangle(2, 2, Width - 5, Height - 5), Math.Min(13, Height / 3));
        e.Graphics.FillPath(shadow, path); e.Graphics.FillPath(fill, path);
        if (Settings.BorderWidth > 0) e.Graphics.DrawPath(border, path);
        var rows = new List<(string Text, bool Emphasized)>();
        if (Settings.ShowBattery) rows.Add((_hasBattery ? $"{_percent}%" : "—%", true));
        if (Settings.ShowClock) rows.Add((DateTime.Now.ToString("HH:mm"), false));
        if (Settings.ShowMemory) rows.Add((_memoryPercent >= 0 ? $"RAM {_memoryPercent}%" : "RAM —", false));

        var imageBox = GetImageBounds();
        var hasBatteryVisual = Settings.ShowBattery;
        if (hasBatteryVisual)
        {
            if (_batteryImage is not null) e.Graphics.DrawImage(_batteryImage, imageBox);
            else
            {
                using var dot = new SolidBrush(GetStatusColor());
                e.Graphics.FillEllipse(dot, imageBox.X + 2, imageBox.Y + imageBox.Height / 2 - 5, 10, 10);
            }
        }

        if (rows.Count == 0) return;
        var left = hasBatteryVisual ? imageBox.Right + 6 : 8;
        var textArea = new RectangleF(left, 3, Math.Max(10, Width - left - 8), Height - 6);
        var rowHeight = textArea.Height / rows.Count;
        using var centered = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center, Trimming = StringTrimming.EllipsisCharacter };
        using var textBrush = new SolidBrush(Color.White);
        for (var i = 0; i < rows.Count; i++)
        {
            var row = rows[i];
            var size = row.Emphasized ? Math.Min(22, rowHeight * .78f) : Math.Min(15, rowHeight * .66f);
            using var font = new Font("Segoe UI", Math.Max(9, size), row.Emphasized ? FontStyle.Bold : FontStyle.Regular, GraphicsUnit.Pixel);
            var rowArea = new RectangleF(textArea.X, textArea.Y + rowHeight * i, textArea.Width, rowHeight);
            e.Graphics.DrawString(row.Text, font, textBrush, rowArea, centered);
        }
    }

    public void RefreshBattery()
    {
        var status = SystemInformation.PowerStatus;
        _hasBattery = status.BatteryLifePercent >= 0;
        _percent = _hasBattery ? (int)Math.Round(status.BatteryLifePercent * 100) : -1;
        _charging = status.PowerLineStatus == PowerLineStatus.Online;
        var memory = new MemoryStatusEx { dwLength = (uint)Marshal.SizeOf<MemoryStatusEx>() };
        _memoryPercent = GlobalMemoryStatusEx(ref memory) ? (int)memory.dwMemoryLoad : -1;
        LoadBatteryImage(); Invalidate(); EnsureTopmost(); if (_pointerOver) _hoverTimer.Start();
    }

    public void ApplySettings()
    {
        Size = new Size(Settings.Width, Settings.Height); PlaceAtBottomRight(); LoadBatteryImage(); Invalidate();
    }

    private Rectangle GetImageBounds()
    {
        var side = Math.Max(16, Math.Min(Height - 18, Width / 2));
        return new Rectangle(11, (Height - side) / 2, side, side);
    }

    private void LoadBatteryImage()
    {
        var path = Settings.ImageFor(Math.Max(0, _percent));
        Image? next = null;
        if (!string.IsNullOrWhiteSpace(path) && File.Exists(path))
        {
            try { using var source = Image.FromFile(path); next = new Bitmap(source); } catch { }
        }
        var old = _batteryImage; _batteryImage = next; old?.Dispose();
    }

    private Color GetStatusColor()
    {
        if (!_hasBattery) return Color.Gray;
        if (_percent <= 10) return Color.FromArgb(244, 67, 54);
        if (!_charging && _percent <= 20) return Color.FromArgb(255, 143, 0);
        if (_charging) return Color.FromArgb(76, 175, 80);
        return Color.FromArgb(255, 193, 7);
    }

    private void ShowEstimate()
    {
        if (!_pointerOver) return;
        var status = SystemInformation.PowerStatus;
        var seconds = _charging ? status.BatteryFullLifetime : status.BatteryLifeRemaining;
        var estimate = seconds < 0 ? "Tiempo restante no disponible" : $"Tiempo estimado: {TimeSpan.FromSeconds(seconds):h\\:mm} h";
        _tip.Show(estimate, this, Width / 2, Height, 4500);
    }

    private void PlaceAtBottomRight()
    {
        var area = Screen.FromPoint(Cursor.Position).WorkingArea;
        Location = new Point(area.Right - Width - Settings.MarginRight, area.Bottom - Height - Settings.MarginBottom);
    }

    private void DragWindow()
    {
        ReleaseCapture(); SendMessage(Handle, 0xA1, (IntPtr)2, IntPtr.Zero); _hoverTimer.Stop(); _tip.Hide(this);
        BeginInvoke(() => { Settings.MarginRight = Math.Max(0, Screen.FromPoint(Bounds.Location).WorkingArea.Right - Bounds.Right); Settings.MarginBottom = Math.Max(0, Screen.FromPoint(Bounds.Location).WorkingArea.Bottom - Bounds.Bottom); Settings.Save(); });
    }

    private static Color ParseColor(string value) { try { return ColorTranslator.FromHtml(value); } catch { return Color.LimeGreen; } }
    private static GraphicsPath RoundedRect(Rectangle bounds, int radius)
    {
        var d = radius * 2; var path = new GraphicsPath();
        path.AddArc(bounds.X, bounds.Y, d, d, 180, 90); path.AddArc(bounds.Right - d, bounds.Y, d, d, 270, 90);
        path.AddArc(bounds.Right - d, bounds.Bottom - d, d, d, 0, 90); path.AddArc(bounds.X, bounds.Bottom - d, d, d, 90, 90); path.CloseFigure(); return path;
    }

    protected override void Dispose(bool disposing) { if (disposing) { _batteryImage?.Dispose(); _hoverTimer.Dispose(); _tip.Dispose(); } base.Dispose(disposing); }
    private static readonly IntPtr HwndTopmost = new(-1);
    private const uint SwpNoSize = 0x0001, SwpNoMove = 0x0002, SwpNoActivate = 0x0010, SwpShowWindow = 0x0040, SwpNoOwnerZOrder = 0x0200;
    [DllImport("user32.dll", SetLastError = true)] private static extern bool SetWindowPos(IntPtr hWnd, IntPtr hWndInsertAfter, int x, int y, int cx, int cy, uint flags);
    [StructLayout(LayoutKind.Sequential)]
    private struct MemoryStatusEx
    {
        public uint dwLength, dwMemoryLoad;
        public ulong ullTotalPhys, ullAvailPhys, ullTotalPageFile, ullAvailPageFile;
        public ulong ullTotalVirtual, ullAvailVirtual, ullAvailExtendedVirtual;
    }
    [DllImport("kernel32.dll", SetLastError = true)] [return: MarshalAs(UnmanagedType.Bool)] private static extern bool GlobalMemoryStatusEx(ref MemoryStatusEx buffer);
    [DllImport("user32.dll")] private static extern bool ReleaseCapture();
    [DllImport("user32.dll", CharSet = CharSet.Auto)] private static extern IntPtr SendMessage(IntPtr hWnd, int msg, IntPtr wParam, IntPtr lParam);
}
