using System.Drawing.Drawing2D;
using System.ComponentModel;
using System.Diagnostics;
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
    public string ChargingColor { get; set; } = "#4CAF50";
    public string DischargingColor { get; set; } = "#FFC107";
    public string LowBatteryColor { get; set; } = "#FF8F00";
    public string CriticalBatteryColor { get; set; } = "#F44336";
    public string BackgroundColor { get; set; } = "#1B1E24";
    public int BackgroundOpacity { get; set; } = 92;
    public int TextSize { get; set; } = 17;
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
    public bool DvdMode { get; set; } = false;
    public int MotionSpeed { get; set; } = 44;
    public List<WidgetImageRule> ImageRules { get; set; } = [];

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

    public string? RuleImageFor(int battery, int memory, DateTime now)
    {
        foreach (var rule in ImageRules ?? [])
        {
            var matches = rule.Kind switch
            {
                ImageRuleKind.Battery => battery >= 0 && battery == rule.Value,
                ImageRuleKind.Memory => memory >= 0 && memory == rule.Value,
                ImageRuleKind.Time => now.Hour * 60 + now.Minute == rule.Value,
                _ => false
            };
            if (matches && !string.IsNullOrWhiteSpace(rule.ImagePath) && File.Exists(rule.ImagePath)) return rule.ImagePath;
        }
        return null;
    }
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
        menu.Items.Add("Activar No molestar", null, async (_, _) => await WindowsDoNotDisturb.ActivateAsync());
        menu.Items.Add(new ToolStripSeparator());
        _startupItem = new ToolStripMenuItem("Iniciar con Windows", null, ToggleStartup);
        menu.Items.Add(_startupItem);
        menu.Items.Add("Cerrar widget", null, (_, _) => Exit());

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
    private readonly SliderField _width = new(60, 400, "px", 20);
    private readonly SliderField _height = new(36, 240, "px", 12);
    private readonly SliderField _motionSpeed = new(5, 160, "px/s", 10);
    private readonly SliderField _right = new(0, 1000, "px", 100);
    private readonly SliderField _bottom = new(0, 1000, "px", 100);
    private readonly SliderField _borderWidth = new(0, 12, "px", 1);
    private readonly SliderField _lowThreshold = new(0, 100, "%", 10);
    private readonly SliderField _mediumThreshold = new(0, 100, "%", 10);
    private readonly SliderField _highThreshold = new(0, 100, "%", 10);
    private readonly SliderField _backgroundOpacity = new(0, 100, "%", 10);
    private readonly SliderField _textSize = new(8, 36, "px", 2);
    private readonly CheckBox _showBattery = new() { Text = "Activada", AutoSize = true };
    private readonly CheckBox _showClock = new() { Text = "Activada", AutoSize = true };
    private readonly CheckBox _showMemory = new() { Text = "Activada", AutoSize = true };
    private readonly Button _borderColor = new() { Text = "Elegir color…", AutoSize = true, UseVisualStyleBackColor = false };
    private readonly (string Name, Func<string> Get, Action<string> Set)[] _imageSlots;
    private readonly Button _chargingColor = new() { Text = "Elegir color…", AutoSize = true, UseVisualStyleBackColor = false };
    private readonly Button _dischargingColor = new() { Text = "Elegir color…", AutoSize = true, UseVisualStyleBackColor = false };
    private readonly Button _backgroundColor = new() { Text = "Elegir color…", AutoSize = true, UseVisualStyleBackColor = false };
    private readonly Button _lowBatteryColor = new() { Text = "Elegir color…", AutoSize = true, UseVisualStyleBackColor = false };
    private readonly Button _criticalBatteryColor = new() { Text = "Elegir color…", AutoSize = true, UseVisualStyleBackColor = false };
    private bool _normalizingThresholds;

    public SettingsForm(WidgetSettings settings)
    {
        _settings = settings;
        Text = "Battery Widget — Ajustes"; FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false; MinimizeBox = false; ShowInTaskbar = true; StartPosition = FormStartPosition.CenterScreen;
        ClientSize = new Size(560, 850); Font = new Font("Segoe UI", 9);
        _imageSlots = [
            ("nivel muy bajo", () => _settings.ImageLow, v => _settings.ImageLow = v),
            ("nivel bajo", () => _settings.ImageMedium, v => _settings.ImageMedium = v),
            ("nivel medio", () => _settings.ImageHigh, v => _settings.ImageHigh = v),
            ("nivel alto", () => _settings.ImageFull, v => _settings.ImageFull = v)];

        var layout = new TableLayoutPanel { Dock = DockStyle.Fill, Padding = new Padding(16), ColumnCount = 2, RowCount = 0, AutoScroll = true };
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 38)); layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 62));
        Controls.Add(layout);
        AddRow(layout, "Mostrar porcentaje de batería", _showBattery);
        AddRow(layout, "Mostrar hora", _showClock);
        AddRow(layout, "Mostrar uso de memoria RAM", _showMemory);
        AddRow(layout, "Ancho del widget", _width);
        AddRow(layout, "Alto del widget", _height);
        AddRow(layout, "Velocidad del movimiento", _motionSpeed);
        AddRow(layout, "Margen desde la derecha", _right);
        AddRow(layout, "Margen desde abajo", _bottom);
        AddRow(layout, "Grosor del borde", _borderWidth);
        AddRow(layout, "Color del borde del widget", _borderColor);
        AddRow(layout, "Color del fondo", _backgroundColor);
        AddRow(layout, "Opacidad del fondo", _backgroundOpacity);
        AddRow(layout, "Tamaño del texto", _textSize);
        AddRow(layout, "Color al cargar", _chargingColor);
        AddRow(layout, "Color al usar la batería", _dischargingColor);
        AddRow(layout, "Color con batería baja", _lowBatteryColor);
        AddRow(layout, "Color con batería crítica", _criticalBatteryColor);
        AddRow(layout, "Umbral imagen nivel bajo (%)", _lowThreshold);
        AddRow(layout, "Umbral imagen nivel medio (%)", _mediumThreshold);
        AddRow(layout, "Umbral imagen nivel alto (%)", _highThreshold);
        var exactImages = new Button { Text = "Editar reglas de imagen…", AutoSize = true };
        AddRow(layout, "Imágenes por valor exacto", exactImages);
        exactImages.Click += (_, _) =>
        {
            using var editor = new ImageRulesForm(_settings.ImageRules ?? []);
            if (editor.ShowDialog(this) != DialogResult.OK) return;
            _settings.ImageRules = editor.Rules;
            SaveAndNotify();
        };
        var doNotDisturb = new Button { Text = "Activar No molestar", AutoSize = true };
        AddRow(layout, "Notificaciones de Windows", doNotDisturb);
        doNotDisturb.Click += async (_, _) =>
        {
            doNotDisturb.Enabled = false;
            try { await WindowsDoNotDisturb.ActivateAsync(this); }
            finally { doNotDisturb.Enabled = true; }
        };
        _borderColor.Click += (_, _) =>
        {
            using var dialog = new ColorDialog { Color = ParseColor(_settings.BorderColor), FullOpen = true };
            if (dialog.ShowDialog(this) == DialogResult.OK) { _settings.BorderColor = ColorTranslator.ToHtml(dialog.Color); _borderColor.BackColor = dialog.Color; SaveAndNotify(); }
        };
        _chargingColor.Click += (_, _) => ChooseColor(_chargingColor, () => _settings.ChargingColor, value => _settings.ChargingColor = value);
        _dischargingColor.Click += (_, _) => ChooseColor(_dischargingColor, () => _settings.DischargingColor, value => _settings.DischargingColor = value);
        _backgroundColor.Click += (_, _) => ChooseColor(_backgroundColor, () => _settings.BackgroundColor, value => _settings.BackgroundColor = value);
        _lowBatteryColor.Click += (_, _) => ChooseColor(_lowBatteryColor, () => _settings.LowBatteryColor, value => _settings.LowBatteryColor = value);
        _criticalBatteryColor.Click += (_, _) => ChooseColor(_criticalBatteryColor, () => _settings.CriticalBatteryColor, value => _settings.CriticalBatteryColor = value);
        foreach (var slot in _imageSlots) AddRow(layout, $"Imagen para {slot.Name}", ImagePicker(slot));
        LoadValues();
        _showBattery.CheckedChanged += (_, _) => ToggleChanged(_showBattery);
        _showClock.CheckedChanged += (_, _) => ToggleChanged(_showClock);
        _showMemory.CheckedChanged += (_, _) => ToggleChanged(_showMemory);
        foreach (var control in new[] { _width, _height, _motionSpeed, _right, _bottom, _borderWidth, _backgroundOpacity, _textSize })
            control.ValueChanged += (_, _) => SaveAndNotify();
        _lowThreshold.ValueChanged += (_, _) => ThresholdChanged(_lowThreshold);
        _mediumThreshold.ValueChanged += (_, _) => ThresholdChanged(_mediumThreshold);
        _highThreshold.ValueChanged += (_, _) => ThresholdChanged(_highThreshold);
    }

    private Control ImagePicker((string Name, Func<string> Get, Action<string> Set) slot)
    {
        var panel = new FlowLayoutPanel { AutoSize = true, WrapContents = false, Margin = new Padding(0, 3, 0, 3) };
        var dropArea = new Panel
        {
            AllowDrop = true, BorderStyle = BorderStyle.FixedSingle, Size = new Size(176, 52),
            BackColor = SystemColors.ControlLight
        };
        var label = new Label
        {
            AllowDrop = true, Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleCenter,
            Text = DropLabel(slot.Get()), Padding = new Padding(4), AutoEllipsis = true
        };
        dropArea.Controls.Add(label);
        var button = new Button { Text = "Elegir…", AutoSize = true };
        void SetImage(string path)
        {
            slot.Set(path);
            label.Text = DropLabel(path);
            SaveAndNotify();
        }
        button.Click += (_, _) =>
        {
            using var dialog = new System.Windows.Forms.OpenFileDialog { Filter = "Imágenes|*.png;*.jpg;*.jpeg;*.bmp;*.gif;*.ico|Todos los archivos|*.*", Title = $"Imagen para {slot.Name}" };
            if (dialog.ShowDialog(this) == DialogResult.OK) SetImage(dialog.FileName);
        };
        var clear = new Button { Text = "×", AutoSize = true };
        clear.Click += (_, _) => SetImage("");
        ConfigureImageDrop(dropArea, SetImage);
        ConfigureImageDrop(label, SetImage);
        panel.Controls.Add(dropArea); panel.Controls.Add(button); panel.Controls.Add(clear); return panel;
    }

    private static string DropLabel(string path) => string.IsNullOrWhiteSpace(path)
        ? "Arrastra una imagen aquí"
        : $"{Path.GetFileName(path)}\nSuelta otra para cambiar";

    private static void ConfigureImageDrop(Control target, Action<string> setImage)
    {
        target.DragEnter += (_, e) =>
        {
            var file = GetDroppedImage(e.Data);
            e.Effect = file is null ? DragDropEffects.None : DragDropEffects.Copy;
        };
        target.DragDrop += (_, e) =>
        {
            var file = GetDroppedImage(e.Data);
            if (file is not null) setImage(file);
        };
    }

    private static string? GetDroppedImage(IDataObject? data)
    {
        if (data?.GetData(DataFormats.FileDrop) is not string[] files) return null;
        var supported = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { ".png", ".jpg", ".jpeg", ".bmp", ".gif", ".ico" };
        return files.FirstOrDefault(file => File.Exists(file) && supported.Contains(Path.GetExtension(file)));
    }

    private void ChooseColor(Button button, Func<string> getColor, Action<string> setColor)
    {
        using var dialog = new ColorDialog { Color = ParseColor(getColor()), FullOpen = true };
        if (dialog.ShowDialog(this) != DialogResult.OK) return;
        setColor(ColorTranslator.ToHtml(dialog.Color));
        button.BackColor = dialog.Color;
        SaveAndNotify();
    }

    private void ThresholdChanged(SliderField changed)
    {
        if (_normalizingThresholds) return;
        _normalizingThresholds = true;
        var low = _lowThreshold.Value;
        var medium = _mediumThreshold.Value;
        var high = _highThreshold.Value;
        if (changed == _lowThreshold)
        {
            low = Math.Min(low, 98);
            if (medium <= low) medium = low + 1;
            if (high <= medium) high = medium + 1;
        }
        else if (changed == _mediumThreshold)
        {
            medium = Math.Clamp(medium, 1, 99);
            if (low >= medium) low = medium - 1;
            if (high <= medium) high = medium + 1;
        }
        else
        {
            high = Math.Max(high, 2);
            if (medium >= high) medium = high - 1;
            if (low >= medium) low = medium - 1;
        }
        _lowThreshold.Value = low;
        _mediumThreshold.Value = medium;
        _highThreshold.Value = high;
        _normalizingThresholds = false;
        SaveAndNotify();
    }

    private void LoadValues()
    {
        _width.Value = _settings.Width; _height.Value = _settings.Height;
        _motionSpeed.Value = Math.Clamp(_settings.MotionSpeed, 5, 160);
        _right.Value = _settings.MarginRight; _bottom.Value = _settings.MarginBottom;
        _borderWidth.Value = _settings.BorderWidth;
        _backgroundOpacity.Value = Math.Clamp(_settings.BackgroundOpacity, 0, 100);
        _textSize.Value = Math.Clamp(_settings.TextSize, 8, 36);
        _settings.LowThreshold = Math.Clamp(_settings.LowThreshold, 0, 98);
        _settings.MediumThreshold = Math.Clamp(_settings.MediumThreshold, _settings.LowThreshold + 1, 99);
        _settings.HighThreshold = Math.Clamp(_settings.HighThreshold, _settings.MediumThreshold + 1, 100);
        _lowThreshold.Value = _settings.LowThreshold;
        _mediumThreshold.Value = _settings.MediumThreshold;
        _highThreshold.Value = _settings.HighThreshold;
        _borderColor.BackColor = ParseColor(_settings.BorderColor);
        _chargingColor.BackColor = ParseColor(_settings.ChargingColor);
        _dischargingColor.BackColor = ParseColor(_settings.DischargingColor);
        _backgroundColor.BackColor = ParseColor(_settings.BackgroundColor);
        _lowBatteryColor.BackColor = ParseColor(_settings.LowBatteryColor);
        _criticalBatteryColor.BackColor = ParseColor(_settings.CriticalBatteryColor);
        _showBattery.Checked = _settings.ShowBattery;
        _showClock.Checked = _settings.ShowClock;
        _showMemory.Checked = _settings.ShowMemory;
        UpdateToggleLabel(_showBattery);
        UpdateToggleLabel(_showClock);
        UpdateToggleLabel(_showMemory);
    }

    private void ReadValues()
    {
        _settings.Width = _width.Value; _settings.Height = _height.Value;
        _settings.MotionSpeed = _motionSpeed.Value;
        _settings.MarginRight = _right.Value; _settings.MarginBottom = _bottom.Value;
        _settings.BorderWidth = _borderWidth.Value;
        _settings.BackgroundOpacity = _backgroundOpacity.Value;
        _settings.TextSize = _textSize.Value;
        _settings.LowThreshold = _lowThreshold.Value;
        _settings.MediumThreshold = _mediumThreshold.Value;
        _settings.HighThreshold = _highThreshold.Value;
        _settings.ShowBattery = _showBattery.Checked;
        _settings.ShowClock = _showClock.Checked;
        _settings.ShowMemory = _showMemory.Checked;
    }

    private void SaveAndNotify() { ReadValues(); _settings.Save(); SettingsChanged?.Invoke(this, EventArgs.Empty); }
    private void ToggleChanged(CheckBox toggle) { UpdateToggleLabel(toggle); SaveAndNotify(); }
    private static void UpdateToggleLabel(CheckBox toggle) => toggle.Text = toggle.Checked ? "Activada" : "Desactivada";
    private static Color ParseColor(string value) { try { return ColorTranslator.FromHtml(value); } catch { return Color.LimeGreen; } }
    private static void AddRow(TableLayoutPanel layout, string text, Control control)
    {
        var row = layout.RowCount; layout.RowCount++;
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        layout.Controls.Add(new Label { Text = text, AutoSize = true, Anchor = AnchorStyles.Left, Padding = new Padding(0, 7, 0, 4) }, 0, row);
        control.Anchor = AnchorStyles.Left; layout.Controls.Add(control, 1, row);
    }
}

internal sealed class SliderField : UserControl
{
    private readonly TrackBar _trackBar;
    private readonly Label _valueLabel;
    private readonly string _suffix;
    public event EventHandler? ValueChanged;

    public SliderField(int minimum, int maximum, string suffix, int tickFrequency)
    {
        _suffix = suffix;
        Height = 42;
        MinimumSize = new Size(230, 42);
        var layout = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 1, Margin = Padding.Empty };
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 56));
        _trackBar = new TrackBar
        {
            Minimum = minimum, Maximum = maximum, TickFrequency = Math.Max(1, tickFrequency),
            SmallChange = 1, LargeChange = Math.Max(1, tickFrequency), TickStyle = TickStyle.BottomRight,
            Dock = DockStyle.Fill, AutoSize = false, Height = 40, Margin = new Padding(0)
        };
        _valueLabel = new Label { Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleCenter, AutoSize = false };
        layout.Controls.Add(_trackBar, 0, 0);
        layout.Controls.Add(_valueLabel, 1, 0);
        Controls.Add(layout);
        _trackBar.ValueChanged += (_, _) => { UpdateLabel(); ValueChanged?.Invoke(this, EventArgs.Empty); };
        UpdateLabel();
    }

    [Browsable(false)]
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public int Value
    {
        get => _trackBar.Value;
        set => _trackBar.Value = Math.Clamp(value, _trackBar.Minimum, _trackBar.Maximum);
    }

    private void UpdateLabel() => _valueLabel.Text = $"{Value} {_suffix}";
}

internal sealed class BatteryForm : Form
{
    private readonly System.Windows.Forms.Timer _hoverTimer = new() { Interval = 1200 };
    private readonly System.Windows.Forms.Timer _motionTimer = new() { Interval = 33 };
    private readonly ToolTip _tip = new() { ShowAlways = true, InitialDelay = 250, ReshowDelay = 100 };
    private Image? _batteryImage;
    private string _loadedImagePath = "";
    private bool _usingRuleImage;
    private int _percent = -1;
    private int _memoryPercent = -1;
    private bool _charging, _hasBattery, _pointerOver;
    private double _motionX, _motionY, _velocityX = 44, _velocityY = 31;
    private long _lastMotionTimestamp;
    public WidgetSettings Settings { get; } = WidgetSettings.Load();
    public event EventHandler? OpenSettingsRequested;

    public BatteryForm()
    {
        FormBorderStyle = FormBorderStyle.None; ShowInTaskbar = false; TopMost = true; StartPosition = FormStartPosition.Manual;
        Size = new Size(Settings.Width, Settings.Height); BackColor = Color.Magenta; TransparencyKey = Color.Magenta;
        DoubleBuffered = true; SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer, true);
        _hoverTimer.Tick += (_, _) => { _hoverTimer.Stop(); ShowEstimate(); };
        _motionTimer.Tick += (_, _) => MoveWidget();
        MouseEnter += (_, _) => { _pointerOver = true; _hoverTimer.Start(); };
        MouseLeave += (_, _) => { _pointerOver = false; _hoverTimer.Stop(); _tip.Hide(this); };
        MouseDown += (_, e) =>
        {
            if (e.Button == MouseButtons.Left && ScreenOffButtonBounds.Contains(e.Location)) { TurnOffScreen(); return; }
            if (e.Button == MouseButtons.Left && MotionSwitchBounds.Contains(e.Location)) { ToggleMotion(); return; }
            if (e.Button == MouseButtons.Right) { OpenSettingsRequested?.Invoke(this, EventArgs.Empty); return; }
            if (e.Button == MouseButtons.Left && !Settings.DvdMode) DragWindow();
        };
        ApplySettings(); RefreshBattery();
        if (Settings.DvdMode) StartMotion();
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
        if (Visible && IsHandleCreated)
        {
            EnsureTopmost();
            if (Settings.DvdMode) StartMotion();
        }
        else _motionTimer.Stop();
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
        var fillColor = ParseColor(Settings.BackgroundColor);
        using var fill = new SolidBrush(Color.FromArgb((int)Math.Round(Settings.BackgroundOpacity * 255d / 100d), fillColor));
        using var border = new Pen(ParseColor(Settings.BorderColor), Settings.BorderWidth);
        using var path = RoundedRect(new Rectangle(2, 2, Width - 5, Height - 5), Math.Min(13, Height / 3));
        e.Graphics.FillPath(shadow, path); e.Graphics.FillPath(fill, path);
        if (Settings.BorderWidth > 0) e.Graphics.DrawPath(border, path);
        var rows = new List<(string Text, bool Emphasized)>();
        if (Settings.ShowBattery) rows.Add((_hasBattery ? $"{_percent}%" : "—%", true));
        if (Settings.ShowClock) rows.Add((DateTime.Now.ToString("HH:mm"), false));
        if (Settings.ShowMemory) rows.Add((_memoryPercent >= 0 ? $"RAM {_memoryPercent}%" : "RAM —", false));

        var imageBox = GetImageBounds();
        var showImage = Settings.ShowBattery || _usingRuleImage;
        if (showImage)
        {
            if (_batteryImage is not null)
            {
                e.Graphics.DrawImage(_batteryImage, imageBox);
                using var imageBorder = new Pen(GetStatusColor(), Math.Max(2, Settings.BorderWidth));
                using var imageOutline = RoundedRect(imageBox, Math.Max(3, imageBox.Height / 6));
                e.Graphics.DrawPath(imageBorder, imageOutline);
            }
            else
            {
                using var dot = new SolidBrush(GetStatusColor());
                e.Graphics.FillEllipse(dot, imageBox.X + 2, imageBox.Y + imageBox.Height / 2 - 5, 10, 10);
            }
        }

        if (rows.Count == 0) { DrawMotionSwitch(e.Graphics); return; }
        var left = showImage ? imageBox.Right + 6 : 8;
        var textArea = new RectangleF(left, 3, Math.Max(10, Width - left - 8), Height - 6);
        var rowHeight = textArea.Height / rows.Count;
        using var centered = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center, Trimming = StringTrimming.EllipsisCharacter };
        using var textBrush = new SolidBrush(Color.White);
        for (var i = 0; i < rows.Count; i++)
        {
            var row = rows[i];
            var rowArea = new RectangleF(textArea.X, textArea.Y + rowHeight * i, textArea.Width, rowHeight);
            if (Settings.ShowMemory && i == rows.Count - 1)
            {
                DrawScreenOffButton(e.Graphics, ScreenOffButtonBounds);
                rowArea.X = ScreenOffButtonBounds.Right + 4;
                rowArea.Width = Math.Max(10, textArea.Right - rowArea.X);
            }
            if (MotionSwitchBounds.IntersectsWith(Rectangle.Ceiling(rowArea)))
                rowArea.Width = Math.Max(10, MotionSwitchBounds.Left - rowArea.X - 3);
            var size = Math.Min(Settings.TextSize, row.Emphasized ? rowHeight * .88f : rowHeight * .78f);
            using var measureFont = new Font("Segoe UI", Math.Max(9, size), FontStyle.Regular, GraphicsUnit.Pixel);
            var measured = e.Graphics.MeasureString(row.Text, measureFont).Width;
            if (measured > rowArea.Width) size = Math.Max(8, size * rowArea.Width / measured);
            using var font = new Font("Segoe UI", Math.Max(9, size), row.Emphasized ? FontStyle.Bold : FontStyle.Regular, GraphicsUnit.Pixel);
            e.Graphics.DrawString(row.Text, font, textBrush, rowArea, centered);
        }
        DrawMotionSwitch(e.Graphics);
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
        Size = new Size(Settings.Width, Settings.Height);
        ApplyMotionSpeed();
        if (_motionTimer.Enabled)
        {
            var area = Screen.FromRectangle(Bounds).WorkingArea;
            _motionX = Math.Clamp(Left, area.Left, Math.Max(area.Left, area.Right - Width));
            _motionY = Math.Clamp(Top, area.Top, Math.Max(area.Top, area.Bottom - Height));
            Location = new Point((int)_motionX, (int)_motionY);
        }
        else PlaceAtBottomRight();
        LoadBatteryImage(); Invalidate();
    }

    private Rectangle MotionSwitchBounds => new(Width - 30, 4, 24, 14);

    private Rectangle ScreenOffButtonBounds
    {
        get
        {
            if (!Settings.ShowMemory) return Rectangle.Empty;
            var rowCount = (Settings.ShowBattery ? 1 : 0) + (Settings.ShowClock ? 1 : 0) + (Settings.ShowMemory ? 1 : 0);
            var memoryRow = rowCount - 1;
            var imageBox = GetImageBounds();
            var left = Settings.ShowBattery || _usingRuleImage ? imageBox.Right + 6 : 8;
            var rowHeight = (Height - 6f) / Math.Max(1, rowCount);
            var side = Math.Clamp((int)Math.Min(18, rowHeight - 2), 12, 18);
            return new Rectangle((int)left, (int)(3 + rowHeight * memoryRow + (rowHeight - side) / 2), side, side);
        }
    }

    private static void DrawScreenOffButton(Graphics graphics, Rectangle bounds)
    {
        using var pen = new Pen(Color.White, 1.8f) { StartCap = LineCap.Round, EndCap = LineCap.Round };
        var centerX = bounds.Left + bounds.Width / 2f;
        var centerY = bounds.Top + bounds.Height / 2f;
        graphics.DrawArc(pen, bounds.Left + 2, bounds.Top + 2, bounds.Width - 4, bounds.Height - 4, 42, 276);
        graphics.DrawLine(pen, centerX, bounds.Top + 1, centerX, centerY + 1);
    }

    private static void TurnOffScreen()
    {
        SendMessage(new IntPtr(0xffff), 0x0112, (IntPtr)0xF170, (IntPtr)2);
    }

    private void DrawMotionSwitch(Graphics graphics)
    {
        var bounds = MotionSwitchBounds;
        using var track = new SolidBrush(Settings.DvdMode ? Color.FromArgb(72, 187, 120) : Color.FromArgb(92, 96, 104));
        using var knob = new SolidBrush(Color.White);
        graphics.SmoothingMode = SmoothingMode.AntiAlias;
        using var trackPath = RoundedRect(bounds, 7);
        graphics.FillPath(track, trackPath);
        var knobX = Settings.DvdMode ? bounds.Right - 11 : bounds.Left + 2;
        graphics.FillEllipse(knob, knobX, bounds.Top + 2, 10, 10);
    }

    private void ToggleMotion()
    {
        Settings.DvdMode = !Settings.DvdMode;
        Settings.Save();
        if (Settings.DvdMode) StartMotion();
        else
        {
            _motionTimer.Stop();
            SaveCurrentPosition();
        }
        _tip.Hide(this);
        Invalidate();
    }

    private void StartMotion()
    {
        if (!Visible || _motionTimer.Enabled) return;
        ApplyMotionSpeed();
        _motionX = Left;
        _motionY = Top;
        _lastMotionTimestamp = Stopwatch.GetTimestamp();
        _motionTimer.Start();
    }

    private void ApplyMotionSpeed()
    {
        var directionX = Math.Sign(_velocityX);
        var directionY = Math.Sign(_velocityY);
        _velocityX = (directionX == 0 ? 1 : directionX) * Settings.MotionSpeed;
        _velocityY = (directionY == 0 ? 1 : directionY) * Settings.MotionSpeed * .7;
    }

    private void MoveWidget()
    {
        var now = Stopwatch.GetTimestamp();
        var elapsed = Math.Clamp(Stopwatch.GetElapsedTime(_lastMotionTimestamp, now).TotalSeconds, 0, 0.1);
        _lastMotionTimestamp = now;
        var area = Screen.FromRectangle(Bounds).WorkingArea;
        var minX = area.Left;
        var maxX = Math.Max(minX, area.Right - Width);
        var minY = area.Top;
        var maxY = Math.Max(minY, area.Bottom - Height);
        _motionX = Bounce(_motionX + _velocityX * elapsed, minX, maxX, ref _velocityX);
        _motionY = Bounce(_motionY + _velocityY * elapsed, minY, maxY, ref _velocityY);
        Location = new Point((int)Math.Round(_motionX), (int)Math.Round(_motionY));
    }

    private static double Bounce(double position, double min, double max, ref double velocity)
    {
        if (max <= min) { velocity = 0; return min; }
        while (position < min || position > max)
        {
            if (position < min) { position = min + (min - position); velocity = Math.Abs(velocity); }
            else { position = max - (position - max); velocity = -Math.Abs(velocity); }
        }
        return position;
    }

    private void SaveCurrentPosition()
    {
        var area = Screen.FromRectangle(Bounds).WorkingArea;
        Settings.MarginRight = Math.Max(0, area.Right - Bounds.Right);
        Settings.MarginBottom = Math.Max(0, area.Bottom - Bounds.Bottom);
        Settings.Save();
    }

    private Rectangle GetImageBounds()
    {
        var side = Math.Max(16, Math.Min(Height - 18, Width / 2));
        return new Rectangle(11, (Height - side) / 2, side, side);
    }

    private void LoadBatteryImage()
    {
        var rulePath = Settings.RuleImageFor(_hasBattery ? _percent : -1, _memoryPercent, DateTime.Now);
        var path = rulePath ?? (Settings.ShowBattery && _hasBattery ? Settings.ImageFor(_percent) : "");
        _usingRuleImage = rulePath is not null;
        if (path == _loadedImagePath) return;
        Image? next = null;
        if (!string.IsNullOrWhiteSpace(path) && File.Exists(path))
        {
            try { using var source = Image.FromFile(path); next = new Bitmap(source); } catch { }
        }
        var old = _batteryImage; _batteryImage = next; _loadedImagePath = path; old?.Dispose();
        if (next is null) _usingRuleImage = false;
    }

    private Color GetStatusColor()
    {
        if (!_hasBattery) return Color.Gray;
        if (_percent <= 10) return ParseColor(Settings.CriticalBatteryColor);
        if (!_charging && _percent <= 20) return ParseColor(Settings.LowBatteryColor);
        if (_charging) return ParseColor(Settings.ChargingColor);
        return ParseColor(Settings.DischargingColor);
    }

    private void ShowEstimate()
    {
        if (!_pointerOver) return;
        var pointer = PointToClient(Cursor.Position);
        if (Settings.ShowMemory && ScreenOffButtonBounds.Contains(pointer))
        {
            _tip.Show("Apagar pantalla", this, ScreenOffButtonBounds.Left, ScreenOffButtonBounds.Bottom, 2500);
            return;
        }
        if (MotionSwitchBounds.Contains(pointer))
        {
            _tip.Show(Settings.DvdMode ? "Movimiento DVD activado — clic para detener" : "Movimiento DVD desactivado — clic para activar", this, Width - 35, 20, 3500);
            return;
        }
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

    protected override void Dispose(bool disposing) { if (disposing) { _batteryImage?.Dispose(); _hoverTimer.Dispose(); _motionTimer.Dispose(); _tip.Dispose(); } base.Dispose(disposing); }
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
