using System.Diagnostics;
using System.Windows.Automation;

namespace BatteryWidget;

internal static class WindowsDoNotDisturb
{
    private static readonly SemaphoreSlim Gate = new(1, 1);

    public static async Task ActivateAsync(IWin32Window? owner = null)
    {
        if (!await Gate.WaitAsync(0)) return;
        try
        {
            Process.Start(new ProcessStartInfo("ms-settings:notifications") { UseShellExecute = true });
            var activated = await Task.Run(FindAndActivate);
            if (!activated)
                MessageBox.Show(owner, "No se pudo confirmar la activación. En Configuración de Windows, activa «No molestar» en Notificaciones.", "No molestar", MessageBoxButtons.OK, MessageBoxIcon.Information);
        }
        catch (Exception)
        {
            MessageBox.Show(owner, "No se pudo abrir la configuración de notificaciones de Windows.", "No molestar", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
        finally { Gate.Release(); }
    }

    private static bool FindAndActivate()
    {
        var deadline = DateTime.UtcNow.AddSeconds(12);
        while (DateTime.UtcNow < deadline)
        {
            try
            {
                foreach (var process in Process.GetProcessesByName("SystemSettings"))
                {
                    using (process)
                    {
                        if (process.MainWindowHandle == IntPtr.Zero) continue;
                        var window = AutomationElement.FromHandle(process.MainWindowHandle);
                        var names = new OrCondition(
                            new PropertyCondition(AutomationElement.NameProperty, "No molestar"),
                            new PropertyCondition(AutomationElement.NameProperty, "Do not disturb"));
                        var matches = window.FindAll(TreeScope.Descendants, names);
                        foreach (AutomationElement match in matches)
                        {
                            var toggle = FindNearbyToggle(match);
                            if (toggle is null) continue;
                            if (toggle.Current.ToggleState == ToggleState.On) return true;
                            if (toggle.Current.ToggleState != ToggleState.Off) continue;
                            toggle.Toggle();
                            Thread.Sleep(500);
                            return toggle.Current.ToggleState == ToggleState.On;
                        }
                    }
                }
            }
            catch (Exception ex) when (ex is ElementNotAvailableException or InvalidOperationException or System.Runtime.InteropServices.COMException or System.ComponentModel.Win32Exception or ArgumentException) { }
            Thread.Sleep(500);
        }
        return false;
    }

    private static TogglePattern? FindNearbyToggle(AutomationElement element)
    {
        var current = element;
        for (var depth = 0; depth < 3 && current is not null; depth++)
        {
            if (current.TryGetCurrentPattern(TogglePattern.Pattern, out var direct)) return (TogglePattern)direct;
            var toggles = current.FindAll(TreeScope.Descendants, new PropertyCondition(AutomationElement.IsTogglePatternAvailableProperty, true));
            if (toggles.Count == 1 && toggles[0].TryGetCurrentPattern(TogglePattern.Pattern, out var nested)) return (TogglePattern)nested;
            current = TreeWalker.ControlViewWalker.GetParent(current);
        }
        return null;
    }
}
