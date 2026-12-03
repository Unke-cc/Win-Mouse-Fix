using WinMouseFix.Shared;
using Drawing = System.Drawing;
using Forms = System.Windows.Forms;
using WinMouseFix.Gui.Models;
using WinMouseFix.Gui.Services;
using WinMouseFix.Runtime;

namespace WinMouseFix.Tray;

internal sealed class TrayApplicationContext : Forms.ApplicationContext
{
    private readonly CoreProcessService coreProcessService = new();
    private readonly ProfileService profileService = new();
    private readonly TrayService trayService;
    private readonly Forms.Timer statusTimer;
    private readonly EventWaitHandle shutdownEvent;
    private readonly EventWaitHandle readyEvent;
    private readonly RegisteredWaitHandle shutdownRegistration;
    private bool exiting;
    private bool disposed;
    private int shutdownRequested;

    public TrayApplicationContext()
    {
        shutdownEvent = new EventWaitHandle(false, EventResetMode.AutoReset, RuntimeNames.TrayShutdownEvent);
        readyEvent = new EventWaitHandle(false, EventResetMode.ManualReset, RuntimeNames.TrayReadyEvent);
        readyEvent.Reset();
        shutdownRegistration = ThreadPool.RegisterWaitForSingleObject(
            shutdownEvent,
            (_, _) => Interlocked.Exchange(ref shutdownRequested, 1),
            null,
            Timeout.Infinite,
            executeOnlyOnce: false);

        trayService = new TrayService(LoadTrayIcon);
        trayService.OpenSettingsRequested += (_, _) => RuntimeLauncher.StartSettingsProcess();
        trayService.ToggleRequested += (_, _) => _ = ToggleEnabledAsync();
        trayService.LightweightModeRequested += (_, _) => ToggleLightweightMode();
        trayService.ExitRequested += (_, _) => ExitApplication();

        statusTimer = new Forms.Timer { Interval = 1000 };
        statusTimer.Tick += (_, _) =>
        {
            if (Interlocked.Exchange(ref shutdownRequested, 0) == 1)
            {
                ExitApplication();
                return;
            }

            trayService.Update(coreProcessService.IsRunning);
        };
        statusTimer.Start();

        try
        {
            var config = profileService.InitializeAsync().GetAwaiter().GetResult().Config;
            if (config.Enabled)
            {
                coreProcessService.Start();
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidDataException)
        {
        }

        trayService.Update(coreProcessService.IsRunning);
        readyEvent.Set();
        MemoryService.TrimWorkingSet();
    }

    protected override void Dispose(bool disposing)
    {
        // Dispose 可能被调用两次（退出线程与 using 收尾各一次）。
        // 没有这道闸门时第二次会去 Reset 已释放的事件句柄，
        // 抛 ObjectDisposedException 让托盘进程以崩溃收场。
        if (disposing && !disposed)
        {
            disposed = true;
            statusTimer.Stop();
            statusTimer.Dispose();
            shutdownRegistration.Unregister(null);
            shutdownEvent.Dispose();
            readyEvent.Reset();
            readyEvent.Dispose();
            trayService.Dispose();
            coreProcessService.Resume();
            coreProcessService.Stop();
        }

        base.Dispose(disposing);
    }

    private async Task ToggleEnabledAsync()
    {
        try
        {
            var config = (await profileService.InitializeAsync()).Config;
            var enabled = !coreProcessService.IsRunning;
            if (enabled)
            {
                coreProcessService.Start();
            }
            else
            {
                coreProcessService.Stop();
            }

            config.Enabled = coreProcessService.IsRunning;
            if (await profileService.SaveCurrentAsync(config))
            {
                coreProcessService.Reload();
            }
            trayService.Update(coreProcessService.IsRunning);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidDataException)
        {
            trayService.ShowBalloon("Win Mouse Fix", $"无法保存设置：{ex.Message}");
        }
    }

    private void ToggleLightweightMode()
    {
        if (trayService.IsLightweightModeChecked)
        {
            if (!RuntimeLauncher.Signal(RuntimeNames.SettingsLightweightEvent) &&
                !RuntimeLauncher.StartSettingsProcess(lightweight: true))
            {
                trayService.SetLightweightModeChecked(false);
            }

            return;
        }

        if (!RuntimeLauncher.StartSettingsProcess())
        {
            trayService.SetLightweightModeChecked(false);
        }
    }

    private void ExitApplication()
    {
        if (exiting)
        {
            return;
        }

        exiting = true;
        RuntimeLauncher.Signal(RuntimeNames.SettingsShutdownEvent);
        ExitThread();
    }

    private static Drawing.Icon LoadTrayIcon(bool running)
    {
        var path = RuntimeLauncher.FindAsset(running ? "WinMouseFix-Tray-White.ico" : "WinMouseFix-Tray.ico")
                   ?? RuntimeLauncher.FindAsset("WinMouseFix-Tray.ico");
        if (path is not null)
        {
            using var icon = new Drawing.Icon(path);
            return (Drawing.Icon)icon.Clone();
        }

        return (Drawing.Icon)Drawing.SystemIcons.Application.Clone();
    }
}
