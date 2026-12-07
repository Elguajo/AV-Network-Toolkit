using System;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Text;
using System.Windows;
using System.Windows.Forms;
using Microsoft.Win32;
using NetworkProfileManager.Helpers;
using NetworkProfileManager.Models;
using NetworkProfileManager.Services;
using NetworkProfileManager.ViewModels;
using NetworkProfileManager.Views;
using Wpf.Ui.Appearance;
using Application = System.Windows.Application;
using FluentWindow = Wpf.Ui.Controls.FluentWindow;
using WindowBackdropType = Wpf.Ui.Controls.WindowBackdropType;

namespace NetworkProfileManager
{
    public partial class App : Application
    {
        private NotifyIcon? _trayIcon;
        private MainWindow? _mainWindow;
        private TrayPopupWindow? _trayPopup;
        private NetworkMonitorService? _networkMonitor;
        private SingleInstance? _instance;
        private DateTime _popupLastClosed = DateTime.MinValue;
        private bool _trayHintShown;

        internal bool IsExiting { get; private set; }

        protected override void OnStartup(StartupEventArgs e)
        {
            if (e.Args.Length > 0 && e.Args[0] == PackageSelfTest.Switch)
            {
                Environment.Exit(PackageSelfTest.Run(e.Args));
                return;
            }
            if (e.Args.Length > 0 && e.Args[0] == ApplicationUpdateHandoff.WorkerSwitch)
            {
                Environment.Exit(System.Threading.Tasks.Task.Run(() => ApplicationUpdateHandoff.RunAsync(e.Args)).GetAwaiter().GetResult());
                return;
            }
            if (e.Args.Length > 0 && e.Args[0] == ProjectApplyElevation.WorkerSwitch)
            {
                int code = e.Args.Length == 3
                    ? System.Threading.Tasks.Task.Run(() => ProjectApplyElevation.RunWorkerAsync(e.Args[1], e.Args[2])).GetAwaiter().GetResult() : 1;
                Environment.Exit(code);
                return;
            }
            // The retired generic file-based worker always fails closed, including malformed invocations.
            if (e.Args.Length > 0 && e.Args[0] == ElevationHelper.WorkerSwitch)
            {
                Environment.Exit(1);
                return;
            }

            // AUD-01: one ordinary instance per user. A second launch shows the running copy
            // (unless it is the --minimized autostart) and exits before touching any data.
            bool startMinimized = Array.Exists(e.Args, a => a == "--minimized");
            bool demoRequested = false;
#if DEBUG
            demoRequested = Array.IndexOf(e.Args, "--demo") >= 0;
#endif
            _instance = SingleInstance.TryAcquire(SingleInstance.CurrentUserName(demoRequested), showExisting: !startMinimized);
            if (_instance == null)
            {
                Shutdown();
                return;
            }

            RegisterFaultHandlers();
            base.OnStartup(e);
            Helpers.SmoothWheelScrolling.Register();

            // Debug-only screenshot fixture: invented data in a throwaway folder,
            // and nothing below may touch the user's real data or Run entry.
            bool demo = false;
#if DEBUG
            demo = DemoMode.TryEnable(e.Args);
#endif

            // Select one verified root before localization/settings or any repository is constructed.
            if (!demo)
            {
                var shutdownMode = ShutdownMode;
                ShutdownMode = ShutdownMode.OnExplicitShutdown;
                var storage = StorageStartup.Run();
                if (storage == null) { Shutdown(); return; }
                AppPaths.Initialize(storage);
                ShutdownMode = shutdownMode;
            }
            DiagnosticLog.Initialize(Path.Combine(AppPaths.DataDirectory, "logs"));
            DiagnosticLog.Write("App.Start", "version=" + typeof(App).Assembly.GetName().Version);

            // Localization must initialize BEFORE any window is constructed so
            // DynamicResource lookups resolve to the right culture.
            LanguageManager.Initialize();

            // If startup is enabled but the registered path no longer matches
            // the current exe (e.g. folder moved), self-heal. Never silently
            // re-enable startup the user disabled.
            if (!demo)
                StartupHelper.RefreshIfEnabled();

            var savedTheme = LoadSavedTheme();
            ApplyTheme(savedTheme);
            SystemEvents.UserPreferenceChanged += OnUserPreferenceChanged;

            InitTrayIcon();

            NotificationService.TrayFallback = (title, msg) =>
            {
                if (_trayIcon == null) return;
                _trayIcon.Visible = false;
                _trayIcon.Visible = true;
                _trayIcon.BalloonTipIcon = ToolTipIcon.None;
                _trayIcon.BalloonTipTitle = title;
                _trayIcon.BalloonTipText = msg;
                _trayIcon.ShowBalloonTip(3500);
            };

            // Watch adapter up/down/IP-change and surface tray balloons.
            if (_trayIcon != null && !demo)
                _networkMonitor = new NetworkMonitorService(_trayIcon);

            _mainWindow = new MainWindow();
            MainWindow = _mainWindow;
            _mainWindow.ContentRendered += (_, _) => StorageFeedback.Flush();
            _mainWindow.Closing += (s, args) =>
            {
                if (!IsExiting)
                {
                    args.Cancel = true;
                    _mainWindow!.Hide();
                    ShowTrayHintOnce();
                    return;
                }
                if (_trayIcon != null) _trayIcon.Visible = false;
            };

            if (!startMinimized)
                _mainWindow.Show();
            _instance.Listen(() => Dispatcher.BeginInvoke(ShowMainWindow));
            InitializeApplicationUpdates();
        }

        protected override void OnSessionEnding(SessionEndingCancelEventArgs e)
        {
            IsExiting = true;
            // Windows logoff/shutdown: keep open project tabs and drafts without prompts (ADR-079).
            _mainWindow?.SaveProjectSession();
            base.OnSessionEnding(e);
        }

        protected override void OnExit(ExitEventArgs e)
        {
            // Static event: detach or the handler outlives the app.
            SystemEvents.UserPreferenceChanged -= OnUserPreferenceChanged;
            _networkMonitor?.Dispose();
            _updates?.Dispose();
            _updateTimer?.Stop();
            _updateTransport?.Dispose();
            _trayIcon?.Dispose();
            // Closing the pipe ends an idle session-lived elevated worker (ADR-077).
            ElevatedApplySession.Shared.Close();
            // Release the instance name last, so an update installer or a new launch starts cleanly.
            _instance?.Dispose();
            base.OnExit(e);
        }

        // ── Unexpected faults (AUD-02, ADR-086) ──────────────────────
        private int _uiFaults;
        private DateTime _lastUiFault = DateTime.MinValue;

        private void RegisterFaultHandlers()
        {
            DispatcherUnhandledException += OnDispatcherUnhandledException;
            AppDomain.CurrentDomain.UnhandledException += (_, e) => DiagnosticLog.Exception(
                e.IsTerminating ? "Fault.Fatal" : "Fault.Background",
                e.ExceptionObject as Exception ?? new InvalidOperationException("Non-exception object thrown."));
            System.Threading.Tasks.TaskScheduler.UnobservedTaskException += (_, e) =>
            {
                DiagnosticLog.Exception("Fault.UnobservedTask", e.Exception);
                e.SetObserved();
            };
        }

        // A failing command or event handler is recorded and the app keeps running with a
        // notice, instead of closing and losing unsaved work. A fault that repeats in a
        // tight loop is left unhandled so the process ends instead of spinning.
        private void OnDispatcherUnhandledException(object sender, System.Windows.Threading.DispatcherUnhandledExceptionEventArgs e)
        {
            DiagnosticLog.Exception("Fault.Ui", e.Exception);
            var now = DateTime.UtcNow;
            _uiFaults = now - _lastUiFault < TimeSpan.FromSeconds(10) ? _uiFaults + 1 : 1;
            _lastUiFault = now;
            if (_uiFaults > 20)
            {
                DiagnosticLog.Write("Fault.UiRepeated");
                return;
            }
            e.Handled = true;
            if (_uiFaults == 1) NotificationService.Error(Loc.Get("Diagnostics.UnexpectedError"));
        }

        // First time the window is hidden to the tray, tell the user it's still
        // running there — otherwise closing looks like a full exit.
        private void ShowTrayHintOnce()
        {
            if (_trayHintShown || _trayIcon == null) return;
            _trayHintShown = true;

            _trayIcon.BalloonTipIcon  = ToolTipIcon.Info;
            _trayIcon.BalloonTipTitle = Loc.Get("Tray.HintTitle", "Arka planda çalışıyor");
            _trayIcon.BalloonTipText  = Loc.Get("Tray.HintText",
                "Uygulama sistem tepsisinde çalışmaya devam ediyor. Çıkmak için tepsi simgesine sağ tıklayıp Çıkış'ı seçin.");
            _trayIcon.ShowBalloonTip(4000);
        }

        // ── Theme persistence ─────────────────────────────────────────
        private static string LoadSavedTheme() => NormalizeTheme(AppSettingsStore.Get("Theme"));

        private static void SaveTheme(string themeName) => AppSettingsStore.Set("Theme", themeName);

        // DarkBlue is again an explicit palette. Older readers safely fold it
        // into Dark; unknown values (or nothing saved yet) follow Windows.
        internal static string NormalizeTheme(string? themeName) => themeName switch
        {
            "Light"              => "Light",
            "Dark"               => "Dark",
            "DarkBlue"           => "DarkBlue",
            _                    => "System",
        };

        // ── Theme ─────────────────────────────────────────────────────
        /// <summary>System follows Windows; Light, Dark and DarkBlue pin the appearance.</summary>
        public static string CurrentThemeName { get; private set; } = "System";

        public static void ApplyTheme(string themeName)
        {
            CurrentThemeName = NormalizeTheme(themeName);
            ApplyCurrentTheme();
            SaveTheme(CurrentThemeName);
        }

        private static void ApplyCurrentTheme()
        {
            // Both calls also pick up the Windows accent colour.
            if (CurrentThemeName == "System")
                ApplicationThemeManager.ApplySystemTheme(updateAccent: true);
            else
                ApplicationThemeManager.Apply(
                    CurrentThemeName == "Light" ? ApplicationTheme.Light : ApplicationTheme.Dark,
                    WindowBackdropType.Mica,
                    updateAccent: true);

            RefreshWindowThemes();
        }

        internal static void RefreshWindowThemes()
        {
            // Update every window, including nested dialogs and tray-owned windows.
            // WPF-UI's owner traversal updates native backdrops only one level deep
            // and does not reset an owned window's previous opaque fallback brush.
            var theme = ApplicationThemeManager.GetAppTheme();
            ProfileToolbarAppearance.Apply(theme);
            WindowThemeAppearance.Refresh();
            PrimaryButtonContrast.Apply(theme);
        }

        // Windows raises this when the user switches light/dark mode or the
        // accent colour. The category is broad, so only re-apply on a real change.
        private void OnUserPreferenceChanged(object sender, UserPreferenceChangedEventArgs e)
        {
            if (e.Category != UserPreferenceCategory.General) return;

            Dispatcher.BeginInvoke(() =>
            {
                // WPF-UI caches the Windows theme and only refreshes it inside
                // Apply, so read it fresh or a light/dark switch goes unnoticed.
                SystemThemeManager.UpdateSystemThemeCache();

                bool accentChanged = ApplicationAccentColorManager.GetColorizationColor()
                                     != ApplicationAccentColorManager.SystemAccent;
                if (NeedsThemeRefresh(CurrentThemeName,
                                      ApplicationThemeManager.GetAppTheme(),
                                      ApplicationThemeManager.GetSystemTheme(),
                                      accentChanged))
                    ApplyCurrentTheme();
            });
        }

        /// <summary>
        /// Whether a Windows settings change needs the theme re-applied: always for a
        /// new accent colour, and for "System" when Windows now wants another theme
        /// than the one showing. Mirrors WPF-UI's ApplySystemTheme mapping.
        /// </summary>
        internal static bool NeedsThemeRefresh(string themeName, ApplicationTheme appTheme,
                                               SystemTheme systemTheme, bool accentChanged)
        {
            if (accentChanged) return true;
            if (themeName != "System") return false;

            var wanted = systemTheme switch
            {
                SystemTheme.Dark or SystemTheme.CapturedMotion or SystemTheme.Glow => ApplicationTheme.Dark,
                SystemTheme.HC1 or SystemTheme.HC2 or SystemTheme.HCBlack or SystemTheme.HCWhite
                    => ApplicationTheme.HighContrast,
                _ => ApplicationTheme.Light,
            };
            return wanted != appTheme;
        }

        // ── Tray ──────────────────────────────────────────────────────
        private void InitTrayIcon()
        {
            _trayIcon = new NotifyIcon
            {
                Icon = GetIcon(),
                Text = Loc.Get("App.Title"),
                Visible = true
            };

            // Right-click opens the same menu: it is where Windows users look for
            // Exit, and the close-to-tray hint tells them to right-click.
            _trayIcon.MouseClick += (s, e) =>
            {
                if (e.Button == MouseButtons.Left || e.Button == MouseButtons.Right)
                    ToggleTrayPopup();
            };
            _trayIcon.DoubleClick += (s, e) =>
            {
                _trayPopup?.Close();
                ShowMainWindow();
            };
        }

        // ── Tray popup ────────────────────────────────────────────────
        private void ToggleTrayPopup()
        {
            if (_trayPopup != null)
            {
                _trayPopup.Close();
                return;
            }

            if ((DateTime.Now - _popupLastClosed).TotalMilliseconds < 400)
                return;

            ShowTrayPopup();
        }

        private void ShowTrayPopup()
        {
            _trayPopup = new TrayPopupWindow();
            _trayPopup.OnBeforeClose = () =>
            {
                _popupLastClosed = DateTime.Now;
                _trayPopup = null;
            };

            var vm = _mainWindow?.DataContext as MainViewModel;
            _trayPopup.Rebuild(
                vm,
                openMain: () => Dispatcher.Invoke(ShowMainWindow),
                openSettings: () => Dispatcher.Invoke(ShowThemeSettings),
                exit: () => Dispatcher.Invoke(() =>
                {
                    // Application.Shutdown bypasses cancellable owned-window closing.
                    // Protect the new project draft before retaining the existing exit flow.
                    if (ConfirmApplicationExit()) ExitApplication();
                }));

            _trayPopup.Show();
            _trayPopup.Activate();
        }

        public static void ShowThemeSettings()
        {
            // Zaten açık olan ThemeSettingsWindow varsa öne getir
            foreach (Window w in Current.Windows)
            {
                if (w is ThemeSettingsWindow existing)
                {
                    existing.Activate();
                    return;
                }
            }

            var win = new ThemeSettingsWindow();

            // MainWindow sadece görünürse owner ata — gizliyse owner'sız aç
            var app = Current as App;
            if (app?._mainWindow != null && app._mainWindow.IsVisible)
                win.Owner = app._mainWindow;

            win.Show(); // ShowDialog değil — tray popup kapanınca dialog da kapanmasın
        }

        internal void ShowMainWindow()
        {
            if (_mainWindow == null) return;
            _mainWindow.ShowFromTray();
        }

        private static Icon GetIcon()
        {
            try
            {
                var exePath = System.Diagnostics.Process.GetCurrentProcess().MainModule?.FileName;
                if (exePath != null)
                {
                    var ico = Icon.ExtractAssociatedIcon(exePath);
                    if (ico != null) return ico;
                }
            }
            catch { }

            foreach (var uri in new[] { "Assets/icon.ico", "Assets/tray_icon.ico" })
            {
                try
                {
                    var sri = Application.GetResourceStream(
                        new Uri($"pack://application:,,,/{uri}", UriKind.Absolute));
                    if (sri != null) return new Icon(sri.Stream);
                }
                catch { }
            }

            return SystemIcons.Application;
        }
    }
}
