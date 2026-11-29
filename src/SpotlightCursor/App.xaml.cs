using System;
using System.IO;
using System.Linq;
using System.Threading;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using SpotlightCursor.Models;
using SpotlightCursor.Native;
using SpotlightCursor.Overlay;
using SpotlightCursor.Services;
using SpotlightCursor.UI;

namespace SpotlightCursor;

public partial class App : Application
{
    private const string MutexName = "SpotlightCursor_SingleInstance_Mutex";
    private const string ShowWindowMessageName = "SpotlightCursor_ShowSettings";

    private Mutex? _instanceMutex;
    private uint _showWindowMessage;
    private HwndSource? _ipcSource;
    private SettingsService? _settingsService;
    private OverlayCoordinator? _coordinator;
    private TrayIconManager? _tray;
    private MainViewModel? _viewModel;
    private MainWindow? _mainWindow;

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        if (e.Args.Any(a => string.Equals(a, "--self-test", StringComparison.OrdinalIgnoreCase)))
        {
            int code = RunSelfTest();
            Shutdown(code);
            return;
        }

        _showWindowMessage = Win32Native.RegisterWindowMessage(ShowWindowMessageName);
        _instanceMutex = new Mutex(true, MutexName, out bool createdNew);
        if (!createdNew)
        {
            Win32Native.PostMessage(Win32Constants.HWND_BROADCAST, _showWindowMessage, IntPtr.Zero, IntPtr.Zero);
            Shutdown(0);
            return;
        }

        RegisterSafetyRestoreHandlers();

        _settingsService = new SettingsService();
        AppSettings settings = _settingsService.Load();

        _coordinator = new OverlayCoordinator(Dispatcher, settings, _settingsService);
        _tray = new TrayIconManager();
        _viewModel = new MainViewModel(settings, _settingsService, _coordinator, _tray);
        _mainWindow = new MainWindow(_viewModel);

        SetupIpcListener();

        _coordinator.HotkeyInvoked += action => _viewModel.HandleHotkeyAction(action);
        _coordinator.EscapeDismissedFocusModes += () => _viewModel.HandleEscapeFocusDismiss();

        _tray.OpenSettingsRequested += () => _mainWindow.BringToFront();
        _tray.ToggleEnabledRequested += () => _viewModel.HandleHotkeyAction(HotkeyAction.ToggleHighlight);
        _tray.ToggleSpotlightRequested += () => _viewModel.HandleHotkeyAction(HotkeyAction.ToggleSpotlight);
        _tray.ToggleMagnifierRequested += () => _viewModel.HandleHotkeyAction(HotkeyAction.ToggleMagnifier);
        _tray.ToggleSingleWindowRequested += () => _viewModel.HandleHotkeyAction(HotkeyAction.ToggleSingleWindow);
        _tray.TriggerPulseRequested += () => _viewModel.HandleHotkeyAction(HotkeyAction.TriggerPulse);
        _tray.PresetRequested += name => _viewModel.ApplyPresetCommand.Execute(name);
        _tray.RestoreCursorRequested += () => _viewModel.RestoreSystemCursorCommand.Execute(null);
        _tray.ExitRequested += ExitApplication;

        _coordinator.Start();
        _tray.UpdateState(settings);

        bool startMinimized = settings.StartMinimizedToTray ||
                              e.Args.Any(a => string.Equals(a, "--minimized", StringComparison.OrdinalIgnoreCase));
        if (!startMinimized)
        {
            _mainWindow.Show();
        }
    }

    private void SetupIpcListener()
    {
        var parameters = new HwndSourceParameters("SpotlightCursor_IpcListener")
        {
            ParentWindow = Win32Constants.HWND_MESSAGE,
            Width = 0,
            Height = 0
        };
        _ipcSource = new HwndSource(parameters);
        _ipcSource.AddHook((IntPtr _, int msg, IntPtr _, IntPtr _, ref bool handled) =>
        {
            if (msg == _showWindowMessage)
            {
                handled = true;
                _mainWindow?.BringToFront();
            }
            return IntPtr.Zero;
        });
    }

    private void RegisterSafetyRestoreHandlers()
    {
        AppDomain.CurrentDomain.UnhandledException += (_, _) => SafeRestoreCursorOnly();
        DispatcherUnhandledException += (_, args) =>
        {
            SafeRestoreCursorOnly();
            args.Handled = false;
        };
        SessionEnding += (_, _) =>
        {
            SafeRestoreCursorOnly();
            ExitApplication();
        };
    }

    private void SafeRestoreCursorOnly()
    {
        try
        {
            _coordinator?.RestoreSystemCursorNow();
        }
        catch
        {
            if (_settingsService?.HasCursorModifiedFlag() == true)
            {
                Win32Native.SystemParametersInfo(Win32Constants.SPI_SETCURSORS, 0, IntPtr.Zero, 0);
                _settingsService.SetCursorModifiedFlag(false);
            }
        }
    }

    private void ExitApplication()
    {
        _mainWindow?.ForceClose();
        Shutdown(0);
    }

    protected override void OnExit(ExitEventArgs e)
    {
        _viewModel?.FlushSave();
        _ipcSource?.Dispose();
        _tray?.Dispose();
        _coordinator?.Dispose();
        _instanceMutex?.Dispose();
        base.OnExit(e);
    }

    private static int RunSelfTest()
    {
        try
        {
            string tempDir = Path.Combine(Path.GetTempPath(), "SpotlightCursor_SelfTest_" + Guid.NewGuid().ToString("N"));
            var settingsSvc = new SettingsService(tempDir);
            var settings = settingsSvc.Load();
            settingsSvc.Save(settings);
            var reloaded = settingsSvc.Load();
            Directory.Delete(tempDir, recursive: true);

            var monitors = MonitorHelper.GetActiveMonitors();
            if (monitors.Count == 0)
            {
                Console.Error.WriteLine("FAIL: No active monitors detected.");
                return 1;
            }

            // Offscreen render smoke test across all modes and shapes.
            var state = new OverlayState();
            long now = Environment.TickCount64;
            state.AddClickRipple(100, 100, MouseButtonKind.Left, reloaded, now);
            state.AddAttentionPulse(100, 100, reloaded, now);

            foreach (HighlightMode mode in Enum.GetValues<HighlightMode>())
            {
                foreach (HighlightShape shape in Enum.GetValues<HighlightShape>())
                {
                    reloaded.Mode = mode;
                    reloaded.Shape = shape;
                    var dv = new DrawingVisual();
                    using (DrawingContext dc = dv.RenderOpen())
                    {
                        OverlayRenderer.Render(
                            dc,
                            new Rect(0, 0, 320, 240),
                            new Point(160, 120),
                            true,
                            reloaded,
                            state,
                            now + 50,
                            (x, y) => new Point(x, y),
                            magnifierActive: false,
                            magnifierDiameterDip: 120);
                    }
                    var rtb = new RenderTargetBitmap(320, 240, 96, 96, PixelFormats.Pbgra32);
                    rtb.Render(dv);
                }
            }

            if (!SystemCursorService.SelfTestSynthesizeAndDestroy(64))
            {
                Console.Error.WriteLine("FAIL: SystemCursorService ARGB cursor synthesis failed.");
                return 1;
            }

            using (var icon = IconGenerator.CreateTrayIcon("#FFD500", active: true))
            {
                if (icon.Width <= 0)
                {
                    Console.Error.WriteLine("FAIL: IconGenerator returned empty icon.");
                    return 1;
                }
            }

            if (!MagnifierLensService.SelfTestInitialize())
            {
                Console.Error.WriteLine("FAIL: Magnification.dll MagInitialize failed.");
                return 1;
            }

            Console.WriteLine($"SELF-TEST OK: Monitors={monitors.Count}, Modes={Enum.GetValues<HighlightMode>().Length}, Shapes={Enum.GetValues<HighlightShape>().Length}, MagAPI=OK, CursorARGB=OK");
            return 0;
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine("SELF-TEST EXCEPTION: " + ex);
            return 1;
        }
    }
}
