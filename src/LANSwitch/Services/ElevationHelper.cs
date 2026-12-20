using System.Diagnostics;
using System.Security;
using System.Security.Principal;
using System.Text;
using System.Xml.Linq;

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

    /// <summary>
    /// If the pre-authorized elevated scheduled task points to this exact executable,
    /// triggers it so manual launches start elevated with zero UAC prompts.
    /// </summary>
    public static bool TryStartViaScheduledTask()
    {
        string? currentExe = Environment.ProcessPath;
        if (string.IsNullOrEmpty(currentExe)) return false;

        string? taskXml = QueryTaskXml();
        if (string.IsNullOrEmpty(taskXml)) return false;

        try
        {
            var doc = XDocument.Parse(taskXml);
            XNamespace ns = doc.Root?.Name.Namespace ?? XNamespace.None;
            string? cmd = doc.Descendants(ns + "Command").FirstOrDefault()?.Value?.Trim().Trim('"');
            if (string.IsNullOrEmpty(cmd)) return false;

            if (!string.Equals(Path.GetFullPath(cmd), Path.GetFullPath(currentExe), StringComparison.OrdinalIgnoreCase))
            {
                return false;
            }

            var psi = new ProcessStartInfo
            {
                FileName = "schtasks.exe",
                Arguments = $"/Run /TN \"{ScheduledTaskName}\"",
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

    public static bool IsAutoStartEnabled()
    {
        string? taskXml = QueryTaskXml();
        if (string.IsNullOrEmpty(taskXml)) return false;

        try
        {
            var doc = XDocument.Parse(taskXml);
            XNamespace ns = doc.Root?.Name.Namespace ?? XNamespace.None;
            var logonTrigger = doc.Descendants(ns + "LogonTrigger").FirstOrDefault();
            if (logonTrigger is null) return false;

            string? enabledAttr = logonTrigger.Element(ns + "Enabled")?.Value;
            // In Task Scheduler XML, omitting <Enabled> means enabled = true.
            return !string.Equals(enabledAttr, "false", StringComparison.OrdinalIgnoreCase);
        }
        catch
        {
            return false;
        }
    }

    public static (bool Ok, string? Error) SetAutoStart(bool enabled)
    {
        return RegisterTask(autoStartOnLogon: enabled);
    }

    public static (bool Ok, string? Error) RegisterTask(bool autoStartOnLogon)
    {
        if (!IsElevated)
        {
            return (false, "Se requieren permisos de administrador para configurar la tarea elevada.");
        }

        string? exePath = Environment.ProcessPath;
        if (string.IsNullOrEmpty(exePath))
        {
            return (false, "No se pudo determinar la ruta del ejecutable.");
        }

        string? tempXml = null;
        try
        {
            using var identity = WindowsIdentity.GetCurrent();
            string userSid = identity.User?.Value ?? throw new InvalidOperationException("No se pudo obtener el SID de usuario.");

            string escapedExe = SecurityElement.Escape(exePath) ?? exePath;
            string escapedSid = SecurityElement.Escape(userSid) ?? userSid;
            string logonEnabled = autoStartOnLogon ? "true" : "false";

            // ExecutionTimeLimit=PT0S prevents Task Scheduler from terminating the tray app after 72h.
            // DisallowStartIfOnBatteries/StopIfGoingOnBatteries=false keeps it running on laptops.
            string xml =
                $"""
                <?xml version="1.0" encoding="UTF-16"?>
                <Task version="1.2" xmlns="http://schemas.microsoft.com/windows/2004/02/mit/task">
                  <RegistrationInfo>
                    <URI>\{ScheduledTaskName}</URI>
                  </RegistrationInfo>
                  <Triggers>
                    <LogonTrigger>
                      <Enabled>{logonEnabled}</Enabled>
                    </LogonTrigger>
                  </Triggers>
                  <Principals>
                    <Principal id="Author">
                      <UserId>{escapedSid}</UserId>
                      <LogonType>InteractiveToken</LogonType>
                      <RunLevel>HighestAvailable</RunLevel>
                    </Principal>
                  </Principals>
                  <Settings>
                    <MultipleInstancesPolicy>IgnoreNew</MultipleInstancesPolicy>
                    <DisallowStartIfOnBatteries>false</DisallowStartIfOnBatteries>
                    <StopIfGoingOnBatteries>false</StopIfGoingOnBatteries>
                    <AllowHardTerminate>true</AllowHardTerminate>
                    <StartWhenAvailable>false</StartWhenAvailable>
                    <RunOnlyIfNetworkAvailable>false</RunOnlyIfNetworkAvailable>
                    <IdleSettings>
                      <StopOnIdleEnd>false</StopOnIdleEnd>
                      <RestartOnIdle>false</RestartOnIdle>
                    </IdleSettings>
                    <AllowStartOnDemand>true</AllowStartOnDemand>
                    <Enabled>true</Enabled>
                    <Hidden>false</Hidden>
                    <RunOnlyIfIdle>false</RunOnlyIfIdle>
                    <WakeToRun>false</WakeToRun>
                    <ExecutionTimeLimit>PT0S</ExecutionTimeLimit>
                    <Priority>7</Priority>
                  </Settings>
                  <Actions Context="Author">
                    <Exec>
                      <Command>{escapedExe}</Command>
                      <Arguments>--from-task</Arguments>
                    </Exec>
                  </Actions>
                </Task>
                """;

            tempXml = Path.Combine(Path.GetTempPath(), $"lanswitch-task-{Guid.NewGuid():N}.xml");
            File.WriteAllText(tempXml, xml, Encoding.Unicode);

            var psi = new ProcessStartInfo
            {
                FileName = "schtasks.exe",
                Arguments = $"/Create /TN \"{ScheduledTaskName}\" /XML \"{tempXml}\" /F",
                CreateNoWindow = true,
                UseShellExecute = false,
                RedirectStandardOutput = true,
                RedirectStandardError = true
            };
            using var proc = Process.Start(psi);
            if (proc is null) return (false, "No se pudo ejecutar schtasks.exe.");
            proc.WaitForExit(5000);

            if (proc.ExitCode == 0)
            {
                return (true, null);
            }

            string err = proc.StandardError.ReadToEnd().Trim();
            return (false, string.IsNullOrEmpty(err) ? "Error al registrar la tarea programada." : err);
        }
        catch (Exception ex)
        {
            return (false, ex.Message);
        }
        finally
        {
            if (tempXml is not null)
            {
                try { File.Delete(tempXml); } catch { }
            }
        }
    }

    private static string? QueryTaskXml()
    {
        try
        {
            var psi = new ProcessStartInfo
            {
                FileName = "schtasks.exe",
                Arguments = $"/Query /TN \"{ScheduledTaskName}\" /XML",
                CreateNoWindow = true,
                UseShellExecute = false,
                RedirectStandardOutput = true,
                RedirectStandardError = true
            };
            using var proc = Process.Start(psi);
            if (proc is null) return null;
            string output = proc.StandardOutput.ReadToEnd();
            proc.WaitForExit(3000);
            return proc.ExitCode == 0 && !string.IsNullOrWhiteSpace(output) ? output : null;
        }
        catch
        {
            return null;
        }
    }
}
