using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;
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

internal sealed class WidgetContext : ApplicationContext
{
    private readonly BatteryForm _widget;
    private readonly NotifyIcon _tray;
    private readonly ToolStripMenuItem _startupItem;
    private readonly System.Windows.Forms.Timer _timer;
    private bool _allowClose;

    public WidgetContext()
    {
        _widget = new BatteryForm();
        _widget.Show();
        _widget.FormClosing += (_, e) =>
        {
            if (!_allowClose)
            {
                e.Cancel = true;
                _widget.Hide();
            }
        };

        var menu = new ContextMenuStrip();
        menu.Items.Add("Mostrar widget", null, (_, _) => ShowWidget());
        menu.Items.Add("Ocultar widget", null, (_, _) => _widget.Hide());
        menu.Items.Add(new ToolStripSeparator());
        _startupItem = new ToolStripMenuItem("Iniciar con Windows", null, ToggleStartup);
        menu.Items.Add(_startupItem);
        menu.Items.Add("Salir", null, (_, _) => Exit());

        _tray = new NotifyIcon
        {
            Text = "Battery Widget",
            Icon = SystemIcons.Information,
            ContextMenuStrip = menu,
            Visible = true
        };
        _tray.DoubleClick += (_, _) => ShowWidget();
        UpdateStartupMenu();

        _timer = new System.Windows.Forms.Timer { Interval = 5000 };
        _timer.Tick += (_, _) => _widget.RefreshBattery();
        _timer.Start();
    }

    private void ShowWidget()
    {
        _widget.Show();
        _widget.Activate();
    }

    private void ToggleStartup(object? sender, EventArgs e)
    {
        using var key = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Run", true);
        if (key is null) return;
        const string name = "BatteryWidget";
        if (key.GetValue(name) is null)
            key.SetValue(name, $"\"{Application.ExecutablePath}\"");
        else
            key.DeleteValue(name, false);
        UpdateStartupMenu();
    }

    private void UpdateStartupMenu()
    {
        using var key = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Run");
        _startupItem.Checked = key?.GetValue("BatteryWidget") is not null;
    }

    private void Exit()
    {
        _timer.Stop();
        _tray.Visible = false;
        _tray.Dispose();
        _allowClose = true;
        _widget.Close();
        ExitThread();
    }
}

internal sealed class BatteryForm : Form
{
    private readonly System.Windows.Forms.Timer _hoverTimer;
    private readonly ToolTip _tip = new() { ShowAlways = true, InitialDelay = 250, ReshowDelay = 100 };
    private int _percent = -1;
    private bool _charging;
    private bool _hasBattery;
    private bool _pointerOver;

    public BatteryForm()
    {
        FormBorderStyle = FormBorderStyle.None;
        ShowInTaskbar = false;
        TopMost = true;
        StartPosition = FormStartPosition.Manual;
        Size = new Size(92, 48);
        BackColor = Color.Magenta;
        TransparencyKey = Color.Magenta;
        DoubleBuffered = true;
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer, true);

        _hoverTimer = new System.Windows.Forms.Timer { Interval = 1200 };
        _hoverTimer.Tick += (_, _) => { _hoverTimer.Stop(); ShowEstimate(); };

        MouseEnter += (_, _) => { _pointerOver = true; _hoverTimer.Start(); };
        MouseLeave += (_, _) => { _pointerOver = false; _hoverTimer.Stop(); _tip.Hide(this); };
        MouseDown += (_, e) => { if (e.Button == MouseButtons.Left) DragWindow(); };
        RefreshBattery();
    }

    protected override bool ShowWithoutActivation => true;

    protected override CreateParams CreateParams
    {
        get
        {
            var cp = base.CreateParams;
            cp.ExStyle |= 0x00000080 | 0x00000020 | 0x08000000; // TOOLWINDOW, TRANSPARENT, NOACTIVATE
            return cp;
        }
    }

    protected override void OnShown(EventArgs e)
    {
        base.OnShown(e);
        PlaceAtBottomRight();
    }

    protected override void OnResize(EventArgs e)
    {
        base.OnResize(e);
        PlaceAtBottomRight();
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
        var color = GetStatusColor();
        using var shadow = new SolidBrush(Color.FromArgb(110, 0, 0, 0));
        using var fill = new SolidBrush(Color.FromArgb(235, 27, 30, 36));
        using var accent = new SolidBrush(color);
        using var textBrush = new SolidBrush(Color.White);
        using var path = RoundedRect(new Rectangle(2, 2, Width - 5, Height - 5), 13);
        e.Graphics.FillPath(shadow, path);
        e.Graphics.FillPath(fill, path);
        e.Graphics.FillEllipse(accent, 12, 19, 10, 10);
        using var font = new Font("Segoe UI", 17, FontStyle.Bold, GraphicsUnit.Pixel);
        e.Graphics.DrawString(_hasBattery ? $"{_percent}%" : "—%", font, textBrush, 28, 10);
    }

    public void RefreshBattery()
    {
        var status = SystemInformation.PowerStatus;
        _hasBattery = status.BatteryLifePercent >= 0;
        _percent = _hasBattery ? (int)Math.Round(status.BatteryLifePercent * 100) : -1;
        _charging = status.PowerLineStatus == PowerLineStatus.Online;
        Invalidate();
        if (_pointerOver) _hoverTimer.Start();
    }

    private Color GetStatusColor()
    {
        if (!_hasBattery) return Color.Gray;
        if (_percent <= 10) return Color.FromArgb(244, 67, 54); // crítico: rojo
        if (!_charging && _percent <= 20) return Color.FromArgb(255, 143, 0); // bajo: naranja
        if (_charging) return Color.FromArgb(76, 175, 80); // cargando: verde
        return Color.FromArgb(255, 193, 7); // descargando: amarillo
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
        Location = new Point(area.Right - Width - 14, area.Bottom - Height - 14);
    }

    private void DragWindow()
    {
        ReleaseCapture();
        SendMessage(Handle, 0xA1, (IntPtr)2, IntPtr.Zero);
        _hoverTimer.Stop();
        _tip.Hide(this);
    }

    private static GraphicsPath RoundedRect(Rectangle bounds, int radius)
    {
        var d = radius * 2;
        var path = new GraphicsPath();
        path.AddArc(bounds.X, bounds.Y, d, d, 180, 90);
        path.AddArc(bounds.Right - d, bounds.Y, d, d, 270, 90);
        path.AddArc(bounds.Right - d, bounds.Bottom - d, d, d, 0, 90);
        path.AddArc(bounds.X, bounds.Bottom - d, d, d, 90, 90);
        path.CloseFigure();
        return path;
    }

    [DllImport("user32.dll")] private static extern bool ReleaseCapture();
    [DllImport("user32.dll", CharSet = CharSet.Auto)] private static extern IntPtr SendMessage(IntPtr hWnd, int msg, IntPtr wParam, IntPtr lParam);
}
