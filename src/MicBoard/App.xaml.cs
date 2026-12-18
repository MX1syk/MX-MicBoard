using System.Threading;
using System.Windows;
using System.Windows.Threading;
using MicBoard.Audio;
using MicBoard.Models;
using MicBoard.Services;
using MicBoard.ViewModels;
using MicBoard.Views;

namespace MicBoard;

public partial class App : System.Windows.Application
{
    private static Mutex? _mutex;
    private TrayService? _tray;
    private AudioEngine? _engine;
    private MainViewModel? _viewModel;

    public static App? AppInstance => Current as App;
    public new MainWindow? MainWindow { get; private set; }
    public AppConfig Config { get; private set; } = new();
    public LibraryData Library { get; private set; } = new();
    public MainViewModel ViewModel => _viewModel ?? throw new InvalidOperationException("应用尚未初始化");
    public AudioEngine Engine => _engine ?? throw new InvalidOperationException("音频引擎尚未初始化");

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        ShutdownMode = ShutdownMode.OnExplicitShutdown;
        AppPaths.EnsureCreated();

        _mutex = new Mutex(true, "MicBoard.SingleInstance", out var createdNew);
        if (!createdNew)
        {
            MessageBox.Show("MicBoard 已经在运行，请看系统托盘。", "MicBoard", MessageBoxButton.OK, MessageBoxImage.Information);
            Shutdown();
            return;
        }

        DispatcherUnhandledException += OnDispatcherUnhandledException;
        AppDomain.CurrentDomain.UnhandledException += (_, args) => Log.Error("未处理异常", args.ExceptionObject as Exception);

        var configService = new ConfigService();
        var libraryService = new LibraryService();
        Config = configService.Load();
        Library = libraryService.Load();

        var hotkeys = new HotkeyService();
        var preview = new PreviewPlayer();
        _engine = new AudioEngine(Config);
        _viewModel = new MainViewModel(Config, Library, configService, libraryService, _engine, hotkeys, preview);

        MainWindow = new MainWindow(_viewModel);
        MainWindow.Closed += OnMainWindowClosed;
        MainWindow.Show();

        _viewModel.Toast += message => MainWindow?.ShowToast(message);
        _viewModel.MicMuteChanged += muted => _tray?.UpdateMicState(muted);
        _viewModel.BgmStateChanged += () => _tray?.UpdateBgmState(_viewModel?.IsBgmPlaying == true);
        _viewModel.MiniBarToggleRequested += () => MainWindow?.ToggleMiniBar();
        _viewModel.ShowMainRequested += ShowMainWindow;

        _tray = new TrayService();
        _tray.ShowRequested += ShowMainWindow;
        _tray.SettingsRequested += () => MainWindow?.OpenSettings();
        _tray.ToggleMicRequested += () => _viewModel?.ToggleMic();
        _tray.StopAllRequested += () => _viewModel?.StopAllSounds();
        _tray.TogglePauseRequested += () => _viewModel?.TogglePauseSounds();
        _tray.ToggleBgmRequested += () => _viewModel?.ToggleBgm();
        _tray.ToggleMiniRequested += () => MainWindow?.ToggleMiniBar();
        _tray.ExitRequested += ShutdownApp;
        _tray.UpdateMicState(Config.MicMuted);
        _tray.UpdateBgmState(false);
        _tray.UpdateMiniState(false);

        try
        {
            _engine.Start();
        }
        catch (Exception ex)
        {
            Log.Error("启动音频引擎失败", ex);
            MainWindow.ShowToast($"音频引擎启动失败：{ex.Message}");
        }
        _viewModel.RefreshDevices();

        var minimized = e.Args.Any(a => a.Equals("--minimized", StringComparison.OrdinalIgnoreCase));
        if (minimized)
        {
            MainWindow.Hide();
        }

        if (!minimized && (Config.FirstRun || (Config.ShowWizardOnStart && !_viewModel.IsCableReady)))
        {
            Dispatcher.BeginInvoke(new Action(() =>
            {
                MainWindow?.OpenSetup(firstRun: Config.FirstRun);
                Config.FirstRun = false;
                configService.Save(Config);
            }), DispatcherPriority.ApplicationIdle);
        }
    }

    public void ShowMainWindow()
    {
        if (MainWindow is null) return;
        MainWindow.Show();
        if (MainWindow.WindowState == WindowState.Minimized) MainWindow.WindowState = WindowState.Normal;
        MainWindow.Activate();
        MainWindow.Topmost = true;
        MainWindow.Topmost = false;
        MainWindow.Focus();
    }

    private void OnMainWindowClosed(object? sender, EventArgs e)
    {
        if (MainWindow?.ForceClose == true)
            ShutdownApp();
    }

    public void ShutdownApp()
    {
        if (MainWindow is not null) MainWindow.ForceClose = true;
        try { _viewModel?.Dispose(); } catch { }
        try { _engine?.Dispose(); } catch { }
        try { _tray?.Dispose(); } catch { }
        try { new ConfigService().Save(Config); } catch { }
        try { new LibraryService().Save(Library); } catch { }
        _mutex?.ReleaseMutex();
        _mutex?.Dispose();
        _mutex = null;
        Shutdown();
    }

    private void OnDispatcherUnhandledException(object sender, DispatcherUnhandledExceptionEventArgs e)
    {
        Log.Error("界面异常", e.Exception);
        MessageBox.Show($"MicBoard 遇到了一个错误：\n\n{e.Exception.Message}\n\n详细信息已写入日志。", "MicBoard",
            MessageBoxButton.OK, MessageBoxImage.Error);
        e.Handled = true;
    }
}
