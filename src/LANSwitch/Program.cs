using LANSwitch.Config;
using LANSwitch.Services;
using LANSwitch.UI;

namespace LANSwitch;

internal static class Program
{
    private const string MutexName = @"Local\LANSwitch_SingleInstance";
    private const string ShowEventName = @"Local\LANSwitch_ShowPopup";

    [STAThread]
    private static void Main(string[] args)
    {
        // Installer maintenance commands (run elevated during setup, then exit immediately).
        string? initLangArg = args.FirstOrDefault(a => a.StartsWith("--init-lang=", StringComparison.OrdinalIgnoreCase));
        if (initLangArg is not null)
        {
            string rawLang = initLangArg["--init-lang=".Length..];
            string? code = LocalizationService.NormalizeInstallerOrCultureCode(rawLang);
            if (!string.IsNullOrEmpty(code))
            {
                var cfg = AppConfig.Load();
                // Preserve an existing explicit language preference on upgrades.
                if (string.IsNullOrWhiteSpace(cfg.Language))
                {
                    cfg.Language = code;
                    cfg.Save();
                }
            }
            return;
        }
        if (args.Any(a => string.Equals(a, "--register-task-onlogon", StringComparison.OrdinalIgnoreCase)))
        {
            ElevationHelper.RegisterTask(autoStartOnLogon: true);
            return;
        }
        if (args.Any(a => string.Equals(a, "--register-task-manual", StringComparison.OrdinalIgnoreCase)))
        {
            ElevationHelper.RegisterTask(autoStartOnLogon: false);
            return;
        }

        bool showOnStart = args.Any(a => string.Equals(a, "--show", StringComparison.OrdinalIgnoreCase));
        bool afterElevate = args.Any(a => string.Equals(a, "--after-elevate", StringComparison.OrdinalIgnoreCase));
        bool fromTask = args.Any(a => string.Equals(a, "--from-task", StringComparison.OrdinalIgnoreCase));

        Mutex? mutex = null;
        bool createdNew = false;

        // When relaunching elevated, give the previous instance a moment to release the mutex.
        int attempts = afterElevate ? 15 : 1;
        for (int i = 0; i < attempts; i++)
        {
            try
            {
                mutex = new Mutex(initiallyOwned: true, MutexName, out createdNew);
            }
            catch (UnauthorizedAccessException)
            {
                // An elevated instance already owns the mutex in this session.
                SignalExistingInstance();
                return;
            }

            if (createdNew) break;
            mutex.Dispose();
            mutex = null;

            if (i < attempts - 1)
            {
                Thread.Sleep(150);
            }
        }

        if (!createdNew || mutex is null)
        {
            SignalExistingInstance();
            return;
        }

        // If launched manually as standard user and the pre-authorized elevated task exists
        // for this exact executable, hand off to it so opening LANSwitch never prompts UAC again.
        if (!ElevationHelper.IsElevated && !fromTask && !afterElevate)
        {
            mutex.ReleaseMutex();
            mutex.Dispose();
            if (ElevationHelper.TryStartViaScheduledTask())
            {
                return;
            }
            mutex = new Mutex(initiallyOwned: true, MutexName, out createdNew);
            if (!createdNew)
            {
                mutex.Dispose();
                SignalExistingInstance();
                return;
            }
        }

        using (mutex)
        {
            EventWaitHandle? showEvent = null;
            RegisteredWaitHandle? waitRegistration = null;

            ApplicationConfiguration.Initialize();

            using var context = new TrayAppContext(showOnStart);

            try
            {
                showEvent = new EventWaitHandle(false, EventResetMode.AutoReset, ShowEventName);
                waitRegistration = ThreadPool.RegisterWaitForSingleObject(
                    showEvent,
                    (_, _) => context.RequestShowPopupFromSecondInstance(),
                    null,
                    Timeout.Infinite,
                    executeOnlyOnce: false);
            }
            catch
            {
                // IPC wake-up is optional; single-instance mutex still protects against duplicates.
            }

            try
            {
                Application.Run(context);
            }
            finally
            {
                waitRegistration?.Unregister(null);
                showEvent?.Dispose();
            }
        }
    }

    private static void SignalExistingInstance()
    {
        try
        {
            if (EventWaitHandle.TryOpenExisting(ShowEventName, out var existing))
            {
                using (existing)
                {
                    existing.Set();
                }
            }
        }
        catch
        {
            // Silently ignore if the running instance belongs to a higher integrity level.
        }
    }
}
