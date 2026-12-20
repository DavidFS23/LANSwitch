using System.Diagnostics;
using System.Security.Principal;

namespace LANSwitch.Services;

public static class ElevationHelper
{
    public const string ScheduledTaskName = "LANSwitch";

    public static bool IsElevated
    {
        get
        {
            using var identity = WindowsIdentity.GetCurrent();
            var principal = new WindowsPrincipal(identity);
            return principal.IsInRole(WindowsBuiltInRole.Administrator);
        }
    }

    public static bool RelaunchElevated(bool openPopup = true)
    {
        string? exePath = Environment.ProcessPath;
        if (string.IsNullOrEmpty(exePath)) return false;

        try
        {
            var psi = new ProcessStartInfo
            {
                FileName = exePath,
                Arguments = openPopup ? "--show --after-elevate" : "--after-elevate",
                UseShellExecute = true,
                Verb = "runas"
            };
            Process.Start(psi);
            return true;
        }
        catch
        {
            // User declined UAC prompt or process could not start.
            return false;
        }
    }

    public static bool IsAutoStartEnabled()
    {
        try
        {
            var psi = new ProcessStartInfo
            {
                FileName = "schtasks.exe",
                Arguments = $"/Query /TN \"{ScheduledTaskName}\"",
                CreateNoWindow = true,
                UseShellExecute = false,
                RedirectStandardOutput = true,
                RedirectStandardError = true
            };
            using var proc = Process.Start(psi);
            if (proc is null) return false;
            proc.WaitForExit(3000);
            return proc.ExitCode == 0;
        }
        catch
        {
            return false;
        }
    }

    public static (bool Ok, string? Error) SetAutoStart(bool enabled)
    {
        if (!IsElevated)
        {
            return (false, "Se requieren permisos de administrador para cambiar el inicio automático.");
        }

        string? exePath = Environment.ProcessPath;
        if (string.IsNullOrEmpty(exePath))
        {
            return (false, "No se pudo determinar la ruta del ejecutable.");
        }

        try
        {
            string args = enabled
                ? $"/Create /TN \"{ScheduledTaskName}\" /TR \"\\\"{exePath}\\\"\" /SC ONLOGON /RL HIGHEST /F"
                : $"/Delete /TN \"{ScheduledTaskName}\" /F";

            var psi = new ProcessStartInfo
            {
                FileName = "schtasks.exe",
                Arguments = args,
                CreateNoWindow = true,
                UseShellExecute = false,
                RedirectStandardOutput = true,
                RedirectStandardError = true
            };
            using var proc = Process.Start(psi);
            if (proc is null) return (false, "No se pudo ejecutar schtasks.exe.");
            proc.WaitForExit(5000);

            if (proc.ExitCode == 0 || (!enabled && proc.ExitCode != 0 && !IsAutoStartEnabled()))
            {
                return (true, null);
            }

            string err = proc.StandardError.ReadToEnd().Trim();
            return (false, string.IsNullOrEmpty(err) ? "Error al actualizar la tarea programada." : err);
        }
        catch (Exception ex)
        {
            return (false, ex.Message);
        }
    }
}
