using System.Collections.ObjectModel;
using System.IO;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using Microsoft.Win32;
using MicBoard.Audio;
using MicBoard.Models;
using MicBoard.Services;

namespace MicBoard.ViewModels;

public sealed class MainViewModel : ObservableObject, IDisposable
{
    private readonly AppConfig _config;
    private readonly LibraryData _library;
    private readonly ConfigService _configService;
    private readonly LibraryService _libraryService;
    private readonly SoundPackService _packService = new();
    private readonly AudioEngine _engine;
    private readonly HotkeyService _hotkeys;
    private readonly PreviewPlayer _preview;
    private readonly DispatcherTimer _timer;
    private readonly DispatcherTimer _saveTimer;

    private string _searchText = string.Empty;
    private string _selectedCategory = "全部";
    private DeviceOption? _selectedMicDevice;
    private DeviceOption? _selectedOutputDevice;
    private DeviceOption? _selectedSystemDevice;
    private ProcessOption? _selectedProcess;
    private string _statusText = "准备中…";
    private string _cableStatusText = "正在检测虚拟声卡…";
    private string _cablePillText = "检测中…";
    private bool _isCableReady;
    private bool _isMicMuted;
    private double _micPeak;
    private double _outputPeak;
    private double _masterVolume;
    private double _micGain;
    private double _soundVolume;
    private double _bgmVolume;
    private double _systemVolume;
    private bool _duckingEnabled;
    private double _duckingLevel;
    private bool _isBgmPlaying;
    private bool _isBgmPaused;
    private string _bgmTitle = "还没有播放音乐";
    private double _bgmPositionSeconds;
    private double _bgmDurationSeconds;
    private int _repeatMode;
    private bool _shuffle;
    private int _currentSection;
    private string _systemCaptureStatus = "未开启";
    private bool _isSystemCapturing;
    private bool _suppressDeviceEvents;
    private int _tickCounter;
    private bool _disposed;

    public MainViewModel(
        AppConfig config,
        LibraryData library,
        ConfigService configService,
        LibraryService libraryService,
        AudioEngine engine,
        HotkeyService hotkeys,
        PreviewPlayer preview)
    {
        _config = config;
        _library = library;
        _configService = configService;
        _libraryService = libraryService;
        _engine = engine;
        _hotkeys = hotkeys;
        _preview = preview;

        _masterVolume = config.MasterVolume;
        _micGain = config.MicGain;
        _soundVolume = config.SoundVolume;
        _bgmVolume = config.BgmVolume;
        _systemVolume = config.SystemVolume;
        _duckingEnabled = config.DuckingEnabled;
        _duckingLevel = config.DuckingLevel;
        _isMicMuted = config.MicMuted;
        _repeatMode = 1;
        _engine.ApplyVolumes();
        _engine.Bgm.TrackEnded += () => Dispatch(HandleBgmEnded);
        _engine.StatusChanged += s => Dispatch(() => StatusText = s);
        _engine.Error += s => Dispatch(() => ShowToast(s));
        _engine.System.StatusChanged += s => Dispatch(() =>
        {
            SystemCaptureStatus = s;
            if (!_engine.System.IsRunning) IsSystemCapturing = false;
        });
        _engine.Sounds.PlaybackChanged += id => Dispatch(() => UpdateSoundPlaying(id));
        _hotkeys.Pressed += OnHotkeyPressed;

        PlaySoundCommand = new RelayCommand<SoundItemViewModel>(s => { if (s is not null) PlaySound(s); });
        StopAllCommand = new RelayCommand(StopAllSounds);
        TogglePauseSoundsCommand = new RelayCommand(TogglePauseSounds);
        AddSoundsCommand = new RelayCommand(() => AddSoundsRequested?.Invoke());
        AddBgmCommand = new RelayCommand(() => AddBgmRequested?.Invoke());
        AddBgmFolderCommand = new RelayCommand(() => AddBgmFolderRequested?.Invoke());
        ToggleMicCommand = new RelayCommand(ToggleMic);
        ToggleBgmCommand = new RelayCommand(ToggleBgm);
        ToggleMiniBarCommand = new RelayCommand(() => MiniBarToggleRequested?.Invoke());
        ToggleMonitorCommand = new RelayCommand(() => MonitorEnabled = !MonitorEnabled);
        NextBgmCommand = new RelayCommand(() => PlayNextBgm(false));
        PrevBgmCommand = new RelayCommand(PlayPreviousBgm);
        CycleRepeatCommand = new RelayCommand(CycleRepeat);
        ToggleShuffleCommand = new RelayCommand(ToggleShuffle);
        OpenSettingsCommand = new RelayCommand(() => OpenSettingsRequested?.Invoke());
        OpenSetupCommand = new RelayCommand(() => OpenSetupRequested?.Invoke());
        OpenAppDataCommand = new RelayCommand(OpenAppData);
        RefreshDevicesCommand = new RelayCommand(RefreshDevices);
        RefreshProcessesCommand = new RelayCommand(RefreshProcesses);
        StartSystemCaptureCommand = new RelayCommand(async () => await StartSystemCaptureAsync());
        StopSystemCaptureCommand = new RelayCommand(StopSystemCapture);
        StartSystemDeviceCaptureCommand = new RelayCommand(StartSystemDeviceCapture);
        ExportPackCommand = new RelayCommand(async () => await ExportPackAsync());
        ImportPackCommand = new RelayCommand(async () => await ImportPackAsync());
        ImportStarterPackCommand = new RelayCommand(async () => await ImportStarterPackAsync());
        PreviewSelectedCommand = new RelayCommand(PreviewSelected);
        PreviewBgmCommand = new RelayCommand(PreviewCurrentBgm);
        SectionCommand = new RelayCommand<string>(SetSection);
        RefreshCableStatusCommand = new RelayCommand(RefreshCableStatus);
        OpenInstallerCommand = new RelayCommand(OpenInstaller);
        OpenSoundSettingsCommand = new RelayCommand(() => new VirtualCableService().OpenWindowsSoundSettings());
        ResetGlobalHotkeysCommand = new RelayCommand(ResetGlobalHotkeys);
        TestCableRequested = new RelayCommand(() => OpenSetupRequested?.Invoke());

        foreach (var category in library.Categories)
            if (!Categories.Contains(category)) Categories.Add(category);
        foreach (var sound in library.Sounds.OrderByDescending(s => s.AddedAt))
            AllSounds.Add(new SoundItemViewModel(sound, this));
        foreach (var track in library.BgmTracks.OrderByDescending(t => t.AddedAt))
            BgmTracks.Add(new BgmTrackViewModel(track, this));
        CurrentBgmPath = string.Empty;

        RefreshDevices();
        RefreshProcesses();
        RefreshCableStatus();
        RefreshFilters();
        ApplyHotkeys();
        OnPropertyChanged(nameof(BgmTitle));
        OnPropertyChanged(nameof(BgmPlayGlyph));

        _timer = new DispatcherTimer(DispatcherPriority.Background) { Interval = TimeSpan.FromMilliseconds(60) };
        _timer.Tick += OnTimerTick;
        _timer.Start();

        _saveTimer = new DispatcherTimer(DispatcherPriority.Background) { Interval = TimeSpan.FromMilliseconds(800) };
        _saveTimer.Tick += (_, _) =>
        {
            _saveTimer.Stop();
            _configService.Save(_config);
            _libraryService.Save(_library);
        };
    }

    public AppConfig Config => _config;
    public AudioEngine Engine => _engine;
    public LibraryData Library => _library;
    public HotkeyService Hotkeys => _hotkeys;
    public PreviewPlayer Preview => _preview;

    public ObservableCollection<SoundItemViewModel> AllSounds { get; } = new();
    public ObservableCollection<SoundItemViewModel> FilteredSounds { get; } = new();
    public ObservableCollection<BgmTrackViewModel> BgmTracks { get; } = new();
    public ObservableCollection<string> Categories { get; } = new() { "全部", "收藏" };
    public ObservableCollection<DeviceOption> MicDevices { get; } = new();
    public ObservableCollection<DeviceOption> OutputDevices { get; } = new();
    public ObservableCollection<DeviceOption> SystemDevices { get; } = new();
    public ObservableCollection<ProcessOption> AudioProcesses { get; } = new();
    public ObservableCollection<GlobalHotkeyViewModel> GlobalHotkeys { get; } = new();

    public ICommand PlaySoundCommand { get; }
    public ICommand StopAllCommand { get; }
    public ICommand TogglePauseSoundsCommand { get; }
    public ICommand AddSoundsCommand { get; }
    public ICommand AddBgmCommand { get; }
    public ICommand AddBgmFolderCommand { get; }
    public ICommand ToggleMicCommand { get; }
    public ICommand ToggleBgmCommand { get; }
    public ICommand ToggleMiniBarCommand { get; }
    public ICommand ToggleMonitorCommand { get; }
    public ICommand NextBgmCommand { get; }
    public ICommand PrevBgmCommand { get; }
    public ICommand CycleRepeatCommand { get; }
    public ICommand ToggleShuffleCommand { get; }
    public ICommand OpenSettingsCommand { get; }
    public ICommand OpenSetupCommand { get; }
    public ICommand OpenAppDataCommand { get; }
    public ICommand RefreshDevicesCommand { get; }
    public ICommand RefreshProcessesCommand { get; }
    public ICommand StartSystemCaptureCommand { get; }
    public ICommand StopSystemCaptureCommand { get; }
    public ICommand StartSystemDeviceCaptureCommand { get; }
    public ICommand ExportPackCommand { get; }
    public ICommand ImportPackCommand { get; }
    public ICommand ImportStarterPackCommand { get; }
    public ICommand PreviewSelectedCommand { get; }
    public ICommand PreviewBgmCommand { get; }
    public ICommand SectionCommand { get; }
    public ICommand RefreshCableStatusCommand { get; }
    public ICommand OpenInstallerCommand { get; }
    public ICommand OpenSoundSettingsCommand { get; }
    public ICommand ResetGlobalHotkeysCommand { get; }
    public ICommand TestCableRequested { get; }

    public event Action<SoundItemViewModel>? EditSoundRequested;
    public event Action<SoundItemViewModel>? BindHotkeyRequested;
    public event Action<SoundItemViewModel>? ChooseColorRequested;
    public event Action<SoundItemViewModel>? RenameSoundRequested;
    public event Action<GlobalHotkeyViewModel>? GlobalHotkeyEditRequested;
    public event Action? AddSoundsRequested;
    public event Action? AddBgmRequested;
    public event Action? AddBgmFolderRequested;
    public event Action? OpenSettingsRequested;
    public event Action? OpenSetupRequested;
    public event Action<string>? Toast;
    public event Action<bool>? MicMuteChanged;
    public event Action? BgmStateChanged;
    public event Action? AppDataOpened;

    public string SearchText
    {
        get => _searchText;
        set { if (Set(ref _searchText, value)) RefreshFilters(); }
    }

    public string SelectedCategory
    {
        get => _selectedCategory;
        set { if (Set(ref _selectedCategory, value)) RefreshFilters(); }
    }

    public DeviceOption? SelectedMicDevice
    {
        get => _selectedMicDevice;
        set
        {
            if (!Set(ref _selectedMicDevice, value) || _suppressDeviceEvents || value is null) return;
            _config.MicDeviceId = value.Id;
            _engine.SetMicDevice(value.Id);
            SaveConfigSoon();
            ShowToast($"麦克风：{value.Name}");
        }
    }

    public DeviceOption? SelectedOutputDevice
    {
        get => _selectedOutputDevice;
        set
        {
            if (!Set(ref _selectedOutputDevice, value) || _suppressDeviceEvents || value is null) return;
            _config.OutputDeviceId = value.Id;
            _engine.RestartOutput();
            SaveConfigSoon();
            if (!AudioDeviceService.IsVirtualName(value.Name))
                ShowToast("提示：当前输出不是虚拟声卡，游戏里听不到这些声音。");
            else
                ShowToast($"虚拟输出：{value.Name}");
        }
    }

    public DeviceOption? SelectedSystemDevice
    {
        get => _selectedSystemDevice;
        set => Set(ref _selectedSystemDevice, value);
    }

    public ProcessOption? SelectedProcess
    {
        get => _selectedProcess;
        set => Set(ref _selectedProcess, value);
    }

    public string StatusText { get => _statusText; set => Set(ref _statusText, value); }
    public string CableStatusText { get => _cableStatusText; set => Set(ref _cableStatusText, value); }
    public string CablePillText { get => _cablePillText; set => Set(ref _cablePillText, value); }
    public bool IsCableReady { get => _isCableReady; set { if (Set(ref _isCableReady, value)) OnPropertyChanged(nameof(CableBadgeBrush)); } }
    public Brush CableBadgeBrush => IsCableReady ? (Brush)Application.Current.Resources["GreenBrush"] : (Brush)Application.Current.Resources["RedBrush"];

    public bool IsMicMuted
    {
        get => _isMicMuted;
        set
        {
            if (!Set(ref _isMicMuted, value)) return;
            _config.MicMuted = value;
            _engine.Mixer.MicMuted = value;
            OnPropertyChanged(nameof(MicMuteText));
            OnPropertyChanged(nameof(MicMuteGlyph));
            MicMuteChanged?.Invoke(value);
            SaveConfigSoon();
        }
    }

    public string MicMuteText => IsMicMuted ? "已静音" : "开麦中";
    public string MicMuteGlyph => IsMicMuted ? "\uE720" : "\uE720";

    public double MicPeak { get => _micPeak; set => Set(ref _micPeak, value); }
    public double OutputPeak { get => _outputPeak; set => Set(ref _outputPeak, value); }
    public double MasterVolume { get => _masterVolume; set { if (Set(ref _masterVolume, value)) { _config.MasterVolume = (float)value; _engine.Mixer.MasterVolume = (float)value; SaveConfigSoon(); } } }
    public double MicGain { get => _micGain; set { if (Set(ref _micGain, value)) { _config.MicGain = (float)value; _engine.Mixer.MicGain = (float)value; SaveConfigSoon(); } } }
    public double SoundVolume { get => _soundVolume; set { if (Set(ref _soundVolume, value)) { _config.SoundVolume = (float)value; _engine.Sounds.RefreshMasterVolume(); SaveConfigSoon(); } } }
    public double BgmVolume { get => _bgmVolume; set { if (Set(ref _bgmVolume, value)) { _config.BgmVolume = (float)value; _engine.Bgm.Volume = (float)value; SaveConfigSoon(); } } }
    public double SystemVolume { get => _systemVolume; set { if (Set(ref _systemVolume, value)) { _config.SystemVolume = (float)value; _engine.System.Provider.Gain = (float)value; SaveConfigSoon(); } } }

    public bool MonitorEnabled
    {
        get => _config.MonitorEnabled;
        set
        {
            if (_config.MonitorEnabled == value) return;
            _config.MonitorEnabled = value;
            _engine.SetMonitorEnabled(value);
            OnPropertyChanged();
            OnPropertyChanged(nameof(MonitorGlyph));
            SaveConfigSoon();
            ShowToast(value ? $"本地监听已开启：{_engine.MonitorDeviceName}" : "本地监听已关闭");
        }
    }

    public double MonitorVolume
    {
        get => _config.MonitorVolume;
        set
        {
            if (Math.Abs(_config.MonitorVolume - value) < 0.001) return;
            _config.MonitorVolume = (float)value;
            _engine.Mixer.MonitorGain = (float)value;
            OnPropertyChanged();
            SaveConfigSoon();
        }
    }

    public string MonitorGlyph => MonitorEnabled ? "\uE767" : "\uE74F";

    public bool DuckingEnabled
    {
        get => _duckingEnabled;
        set { if (Set(ref _duckingEnabled, value)) { _config.DuckingEnabled = value; _engine.Mixer.DuckingEnabled = value; SaveConfigSoon(); } }
    }

    public double DuckingLevel
    {
        get => _duckingLevel;
        set { if (Set(ref _duckingLevel, value)) { _config.DuckingLevel = (float)value; _engine.Mixer.DuckingLevel = (float)value; SaveConfigSoon(); } }
    }

    public int OutputLatencyMs
    {
        get => _config.OutputLatencyMs;
        set
        {
            var clamped = Math.Clamp(value, 10, 200);
            if (_config.OutputLatencyMs == clamped) return;
            _config.OutputLatencyMs = clamped;
            OnPropertyChanged();
            _engine.RestartOutput();
            SaveConfigSoon();
        }
    }

    public string LatencyText => _engine.OutputLatencyMs > 0 ? $"{_engine.OutputLatencyMs} ms" : "—";

    public bool IsBgmPlaying { get => _isBgmPlaying; set { if (Set(ref _isBgmPlaying, value)) { OnPropertyChanged(nameof(BgmPlayGlyph)); BgmStateChanged?.Invoke(); } } }
    public bool IsBgmPaused { get => _isBgmPaused; set => Set(ref _isBgmPaused, value); }
    public string BgmPlayGlyph => IsBgmPlaying ? "\uE769" : "\uE768";
    public string BgmTitle { get => _bgmTitle; set => Set(ref _bgmTitle, value); }
    public string CurrentBgmPath { get; private set; } = string.Empty;
    public double BgmPositionSeconds { get => _bgmPositionSeconds; set { if (Set(ref _bgmPositionSeconds, value)) OnPropertyChanged(nameof(BgmPositionText)); } }
    public double BgmDurationSeconds { get => _bgmDurationSeconds; set { if (Set(ref _bgmDurationSeconds, value)) OnPropertyChanged(nameof(BgmDurationText)); } }
    public string BgmPositionText => TimeSpan.FromSeconds(Math.Max(0, BgmPositionSeconds)).ToString(@"m\:ss");
    public string BgmDurationText => TimeSpan.FromSeconds(Math.Max(0, BgmDurationSeconds)).ToString(@"m\:ss");
    public double BgmProgress => BgmDurationSeconds <= 0 ? 0 : Math.Clamp(BgmPositionSeconds / BgmDurationSeconds, 0, 1);
    public bool IsSeekingBgm { get; set; }

    public int RepeatMode
    {
        get => _repeatMode;
        set
        {
            if (!Set(ref _repeatMode, Math.Clamp(value, 0, 2))) return;
            OnPropertyChanged(nameof(RepeatText));
            OnPropertyChanged(nameof(RepeatActive));
        }
    }

    public string RepeatText => RepeatMode switch { 0 => "顺序", 1 => "列表循环", _ => "单曲循环" };
    public bool RepeatActive => RepeatMode != 0;
    public bool Shuffle { get => _shuffle; set => Set(ref _shuffle, value); }

    public int CurrentSection
    {
        get => _currentSection;
        set
        {
            if (!Set(ref _currentSection, value)) return;
            OnPropertyChanged(nameof(IsSoundsView));
            OnPropertyChanged(nameof(IsBgmView));
            OnPropertyChanged(nameof(IsSystemView));
        }
    }

    public bool IsSoundsView => CurrentSection == 0;
    public bool IsBgmView => CurrentSection == 1;
    public bool IsSystemView => CurrentSection == 2;

    public string SystemCaptureStatus { get => _systemCaptureStatus; set => Set(ref _systemCaptureStatus, value); }
    public bool IsSystemCapturing { get => _isSystemCapturing; set => Set(ref _isSystemCapturing, value); }
    public string SoundCountText => FilteredSounds.Count == AllSounds.Count ? $"{AllSounds.Count} 个音效" : $"{FilteredSounds.Count} / {AllSounds.Count} 个音效";
    public bool HasNoSounds => FilteredSounds.Count == 0;
    public bool HasNoBgm => BgmTracks.Count == 0;

    public string? SelectedPreviewPath { get; set; }

    public bool StartWithWindows
    {
        get => _config.StartWithWindows;
        set
        {
            if (_config.StartWithWindows == value) return;
            _config.StartWithWindows = value;
            StartupService.SetEnabled(value);
            OnPropertyChanged();
            SaveConfigSoon();
        }
    }

    public bool MinimizeToTray
    {
        get => _config.MinimizeToTray;
        set
        {
            if (_config.MinimizeToTray == value) return;
            _config.MinimizeToTray = value;
            OnPropertyChanged();
            SaveConfigSoon();
        }
    }

    public bool ShowWizardOnStart
    {
        get => _config.ShowWizardOnStart;
        set
        {
            if (_config.ShowWizardOnStart == value) return;
            _config.ShowWizardOnStart = value;
            OnPropertyChanged();
            SaveConfigSoon();
        }
    }

    public string AppVersion => "1.0.0";
    public string DataFolder => AppPaths.Root;
    public string SoundStats => $"{AllSounds.Count} 个音效 · {BgmTracks.Count} 首 BGM";
    public string AdminModeText => IsAdministrator ? "管理员模式：是" : "管理员模式：否";
    public bool IsAdministrator
    {
        get
        {
            try
            {
                using var identity = System.Security.Principal.WindowsIdentity.GetCurrent();
                var principal = new System.Security.Principal.WindowsPrincipal(identity);
                return principal.IsInRole(System.Security.Principal.WindowsBuiltInRole.Administrator);
            }
            catch { return false; }
        }
    }

    public void ResetGlobalHotkeys()
    {
        _config.GlobalHotkeys = new Dictionary<string, string>
        {
            ["bgm.toggle"] = "Ctrl+Alt+P",
            ["bgm.next"] = "Ctrl+Alt+Right",
            ["bgm.prev"] = "Ctrl+Alt+Left",
            ["mic.mute"] = "Ctrl+Alt+M",
            ["sounds.stop"] = "Ctrl+Alt+S",
            ["sounds.pause"] = "Ctrl+Alt+Z",
            ["system.toggle"] = "Ctrl+Alt+U",
            ["mini.toggle"] = "Ctrl+Alt+B",
            ["window.show"] = "Ctrl+Alt+O"
        };
        ApplyHotkeys();
        SaveConfigSoon();
        ShowToast("全局快捷键已恢复默认");
    }

    public void OpenLogFolder()
    {
        try { System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(AppPaths.Logs) { UseShellExecute = true }); }
        catch (Exception ex) { ShowToast($"打开日志目录失败：{ex.Message}"); }
    }

    public void RestartAsAdministrator()
    {
        try
        {
            var exe = Environment.ProcessPath;
            if (string.IsNullOrWhiteSpace(exe)) return;
            var psi = new System.Diagnostics.ProcessStartInfo(exe)
            {
                UseShellExecute = true,
                Verb = "runas",
                Arguments = "--elevated"
            };
            System.Diagnostics.Process.Start(psi);
            if (Application.Current is App app) app.ShutdownApp();
        }
        catch (Exception ex)
        {
            ShowToast($"以管理员身份重启失败：{ex.Message}");
        }
    }

    public void RefreshFilters()
    {
        FilteredSounds.Clear();
        IEnumerable<SoundItemViewModel> query = AllSounds;
        if (SelectedCategory == "收藏")
            query = query.Where(s => s.IsFavorite);
        else if (SelectedCategory != "全部")
            query = query.Where(s => string.Equals(s.Category, SelectedCategory, StringComparison.CurrentCultureIgnoreCase));
        if (!string.IsNullOrWhiteSpace(SearchText))
            query = query.Where(s => s.Name.Contains(SearchText.Trim(), StringComparison.CurrentCultureIgnoreCase) ||
                                     s.Category.Contains(SearchText.Trim(), StringComparison.CurrentCultureIgnoreCase));
        foreach (var item in query) FilteredSounds.Add(item);
        OnPropertyChanged(nameof(SoundCountText));
        OnPropertyChanged(nameof(HasNoSounds));
    }

    public void RefreshDevices()
    {
        _suppressDeviceEvents = true;
        try
        {
            var mics = _engine.Devices.GetCaptureDevices();
            var outputs = _engine.Devices.GetRenderDevices();
            var systemOutputs = outputs.ToList();
            MicDevices.Clear();
            OutputDevices.Clear();
            SystemDevices.Clear();
            foreach (var mic in mics) MicDevices.Add(mic);
            foreach (var output in outputs) OutputDevices.Add(output);
            foreach (var output in systemOutputs) SystemDevices.Add(output);

            SelectedMicDevice = MicDevices.FirstOrDefault(d => d.Id == _config.MicDeviceId)
                                 ?? MicDevices.FirstOrDefault(d => d.IsDefault && !AudioDeviceService.IsVirtualName(d.Name))
                                 ?? MicDevices.FirstOrDefault();
            SelectedOutputDevice = OutputDevices.FirstOrDefault(d => d.Id == _config.OutputDeviceId)
                                   ?? OutputDevices.FirstOrDefault(d => d.Name.Contains("CABLE Input", StringComparison.OrdinalIgnoreCase))
                                   ?? OutputDevices.FirstOrDefault(d => d.IsDefault);
            SelectedSystemDevice = SystemDevices.FirstOrDefault(d => d.Id == _config.SystemCaptureDeviceId)
                                   ?? SystemDevices.FirstOrDefault(d => d.IsDefault && !AudioDeviceService.IsVirtualName(d.Name))
                                   ?? SystemDevices.FirstOrDefault(d => !AudioDeviceService.IsVirtualName(d.Name))
                                   ?? SystemDevices.FirstOrDefault();
        }
        finally
        {
            _suppressDeviceEvents = false;
        }
        RefreshCableStatus();
    }

    public void RefreshProcesses()
    {
        var selectedId = SelectedProcess?.ProcessId;
        var list = _engine.Devices.GetAudioProcesses();
        AudioProcesses.Clear();
        foreach (var process in list) AudioProcesses.Add(process);
        SelectedProcess = AudioProcesses.FirstOrDefault(p => p.ProcessId == selectedId)
                          ?? AudioProcesses.FirstOrDefault(p => string.Equals(p.ProcessName, _config.SystemCaptureProcessName, StringComparison.OrdinalIgnoreCase))
                          ?? AudioProcesses.FirstOrDefault();
    }

    public void RefreshCableStatus()
    {
        var status = _engine.Devices.DetectVirtualCable();
        IsCableReady = status.IsReady;
        CableStatusText = status.StatusText;
        CablePillText = status.IsReady
            ? "VB-CABLE 已就绪"
            : status.PairKind switch
            {
                "Dubbing" => "Dubbing 驱动失效",
                "VoiceMeeter" => "VoiceMeeter 未就绪",
                _ => "未检测到 VB-CABLE"
            };
    }

    public void ApplyHotkeys()
    {
        var actions = new Dictionary<string, HotkeyGesture?>(StringComparer.OrdinalIgnoreCase);
        foreach (var (key, text) in _config.GlobalHotkeys)
            actions[key] = HotkeyFormatter.FromText(text);
        foreach (var sound in AllSounds)
            actions[$"sound:{sound.Model.Id}"] = HotkeyFormatter.FromStorage(sound.Model.Hotkey);

        // 自己先检查重复，重复项在界面上标红
        var duplicates = actions
            .Where(kv => kv.Value is not null && !kv.Value.IsEmpty)
            .GroupBy(kv => HotkeyFormatter.ToStorage(kv.Value))
            .Where(g => g.Key.Length > 0 && g.Count() > 1)
            .SelectMany(g => g.Select(kv => kv.Key))
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        _hotkeys.Apply(actions);
        foreach (var sound in AllSounds)
        {
            var action = $"sound:{sound.Model.Id}";
            sound.HotkeyError = duplicates.Contains(action) || _hotkeys.Conflicts.Contains(action)
                ? "快捷键冲突"
                : null;
        }
        RefreshGlobalHotkeyList();
    }

    private void RefreshGlobalHotkeyList()
    {
        var labels = new (string Key, string Label)[]
        {
            ("bgm.toggle", "BGM 播放 / 暂停"),
            ("bgm.next", "下一首 BGM"),
            ("bgm.prev", "上一首 BGM"),
            ("mic.mute", "麦克风静音 / 开麦"),
            ("sounds.pause", "暂停 / 继续音效"),
            ("sounds.stop", "取消全部音效（立即停止）"),
            ("system.toggle", "系统声音开关"),
            ("mini.toggle", "显示 / 隐藏迷你条"),
            ("window.show", "显示主窗口")
        };
        GlobalHotkeys.Clear();
        foreach (var (key, label) in labels)
        {
            _config.GlobalHotkeys.TryGetValue(key, out var text);
            var gesture = HotkeyFormatter.FromText(text);
            GlobalHotkeys.Add(new GlobalHotkeyViewModel(key, label, gesture, this)
            {
                HasConflict = _hotkeys.Conflicts.Contains(key)
            });
        }
    }

    public void SetGlobalHotkey(string action, HotkeyGesture? gesture)
    {
        _config.GlobalHotkeys[action] = gesture is null || gesture.IsEmpty ? string.Empty : gesture.Display;
        ApplyHotkeys();
        SaveConfigSoon();
    }

    public void RequestEditGlobalHotkey(GlobalHotkeyViewModel item) => GlobalHotkeyEditRequested?.Invoke(item);

    private void OnHotkeyPressed(string action)
    {
        if (action.StartsWith("sound:", StringComparison.OrdinalIgnoreCase))
        {
            var id = action[6..];
            var sound = AllSounds.FirstOrDefault(s => s.Model.Id == id);
            if (sound is not null) PlaySound(sound);
            return;
        }
        switch (action)
        {
            case "bgm.toggle": ToggleBgm(); break;
            case "bgm.next": PlayNextBgm(false); break;
            case "bgm.prev": PlayPreviousBgm(); break;
            case "mic.mute": ToggleMic(); break;
            case "sounds.stop": StopAllSounds(); break;
            case "sounds.pause": TogglePauseSounds(); break;
            case "system.toggle": if (IsSystemCapturing) StopSystemCapture(); else _ = StartSystemCaptureAsync(); break;
            case "mini.toggle": MiniBarToggleRequested?.Invoke(); break;
            case "window.show": ShowMainRequested?.Invoke(); break;
        }
    }

    public event Action? MiniBarToggleRequested;
    public event Action? ShowMainRequested;

    public void PlaySound(SoundItemViewModel sound)
    {
        if (sound.IsMissing)
        {
            ShowToast($"文件不存在：{sound.Name}");
            return;
        }
        var started = _engine.Sounds.Play(sound.Model);
        sound.IsPlaying = started || (sound.Model.Loop && _engine.Sounds.IsPlaying(sound.Model.Id));
        OnPropertyChanged(nameof(SoundCountText));
    }

    public void PreviewSound(SoundItemViewModel sound)
    {
        try
        {
            SelectedPreviewPath = sound.Model.PlaybackPath;
            _preview.Play(sound.Model.PlaybackPath);
            ShowToast($"试听：{sound.Name}（只在本机播放）");
        }
        catch (Exception ex)
        {
            ShowToast($"试听失败：{ex.Message}");
        }
    }

    public void PreviewSelected()
    {
        var sound = FilteredSounds.FirstOrDefault();
        if (sound is not null) PreviewSound(sound);
    }

    public void PreviewCurrentBgm()
    {
        var path = !string.IsNullOrWhiteSpace(CurrentBgmPath)
            ? CurrentBgmPath
            : BgmTracks.FirstOrDefault(t => !t.IsMissing)?.Model.FilePath;
        if (string.IsNullOrWhiteSpace(path))
        {
            ShowToast("BGM 列表是空的，先添加音乐");
            return;
        }
        try
        {
            _preview.Play(path);
            ShowToast("正在本地试听 BGM（不会进入麦克风）");
        }
        catch (Exception ex)
        {
            ShowToast($"BGM 试听失败：{ex.Message}");
        }
    }

    public void ToggleSound(SoundItemViewModel sound)
    {
        if (_engine.Sounds.IsPlaying(sound.Model.Id)) _engine.Sounds.Stop(sound.Model.Id);
        else PlaySound(sound);
    }

    public void StopAllSounds()
    {
        _engine.Sounds.StopAll();
        foreach (var sound in AllSounds) sound.IsPlaying = false;
        ShowToast("已取消全部音效");
    }

    public void TogglePauseSounds()
    {
        var service = _engine.Sounds;
        if (service.AnyPaused)
        {
            service.ResumeAll();
            ShowToast("继续播放音效");
        }
        else if (service.ActiveCount > 0)
        {
            service.PauseAll();
            ShowToast("已暂停正在播放的音效");
        }
        else
        {
            ShowToast("没有正在播放的音效");
        }
    }

    public void ToggleMic()
    {
        IsMicMuted = !IsMicMuted;
        ShowToast(IsMicMuted ? "麦克风已静音，音效仍会播放" : "麦克风已开麦");
    }

    public void ToggleBgm()
    {
        if (string.IsNullOrWhiteSpace(CurrentBgmPath) || BgmTracks.Count == 0)
        {
            var first = BgmTracks.FirstOrDefault(t => !t.IsMissing) ?? BgmTracks.FirstOrDefault();
            if (first is null)
            {
                ShowToast("BGM 列表是空的，先添加几首歌吧");
                return;
            }
            PlayBgm(first);
            return;
        }

        if (_engine.Bgm.IsPlaying)
        {
            _engine.Bgm.Pause();
            IsBgmPlaying = false;
            IsBgmPaused = true;
        }
        else if (_engine.Bgm.IsPaused)
        {
            _engine.Bgm.Play();
            IsBgmPlaying = true;
            IsBgmPaused = false;
        }
        else
        {
            _engine.Bgm.Play();
            IsBgmPlaying = true;
            IsBgmPaused = false;
        }
    }

    public void PlayBgm(BgmTrackViewModel track)
    {
        if (track.IsMissing)
        {
            ShowToast($"音乐文件不存在：{track.Model.FilePath}");
            return;
        }
        _engine.Bgm.Volume = (float)BgmVolume;
        var ok = _engine.Bgm.Open(track.Model.FilePath, RepeatMode == 2);
        if (!ok)
        {
            ShowToast("打开 BGM 失败，请确认文件格式");
            return;
        }
        CurrentBgmPath = track.Model.FilePath;
        BgmTitle = track.Title;
        BgmDurationSeconds = track.Model.DurationSeconds;
        BgmPositionSeconds = 0;
        foreach (var item in BgmTracks) item.IsCurrent = string.Equals(item.Model.FilePath, track.Model.FilePath, StringComparison.OrdinalIgnoreCase);
        IsBgmPlaying = true;
        IsBgmPaused = false;
        OnPropertyChanged(nameof(CurrentBgmPath));
        BgmStateChanged?.Invoke();
    }

    public void PlayNextBgm(bool fromEnd)
    {
        if (BgmTracks.Count == 0) { ToggleBgm(); return; }
        var currentIndex = BgmTracks.ToList().FindIndex(t => string.Equals(t.Model.FilePath, CurrentBgmPath, StringComparison.OrdinalIgnoreCase));
        int nextIndex;
        if (Shuffle)
        {
            if (BgmTracks.Count == 1) nextIndex = 0;
            else
            {
                do { nextIndex = Random.Shared.Next(BgmTracks.Count); }
                while (nextIndex == currentIndex && BgmTracks.Count > 1);
            }
        }
        else
        {
            nextIndex = currentIndex + 1;
            if (nextIndex >= BgmTracks.Count)
            {
                if (RepeatMode == 1 || !fromEnd) nextIndex = 0;
                else { StopBgm(); return; }
            }
        }
        var next = BgmTracks[nextIndex];
        if (next.IsMissing) { PlayNextBgm(fromEnd); return; }
        PlayBgm(next);
    }

    public void PlayPreviousBgm()
    {
        if (BgmTracks.Count == 0) return;
        var currentIndex = BgmTracks.ToList().FindIndex(t => string.Equals(t.Model.FilePath, CurrentBgmPath, StringComparison.OrdinalIgnoreCase));
        var prev = currentIndex <= 0 ? BgmTracks.Count - 1 : currentIndex - 1;
        PlayBgm(BgmTracks[prev]);
    }

    private void HandleBgmEnded()
    {
        IsBgmPlaying = false;
        IsBgmPaused = false;
        PlayNextBgm(true);
    }

    public void StopBgm()
    {
        _engine.Bgm.Stop();
        IsBgmPlaying = false;
        IsBgmPaused = false;
    }

    public void CycleRepeat()
    {
        RepeatMode = (RepeatMode + 1) % 3;
        _engine.Bgm.Loop = RepeatMode == 2;
        ShowToast($"播放模式：{RepeatText}");
    }

    public void ToggleShuffle()
    {
        Shuffle = !Shuffle;
        ShowToast(Shuffle ? "随机播放已开启" : "随机播放已关闭");
    }

    public void SeekBgm(double seconds)
    {
        if (BgmDurationSeconds <= 0) return;
        _engine.Bgm.Seek(TimeSpan.FromSeconds(Math.Clamp(seconds, 0, BgmDurationSeconds)));
        BgmPositionSeconds = Math.Clamp(seconds, 0, BgmDurationSeconds);
    }

    public void ImportSoundFiles(IEnumerable<string> paths)
    {
        var targetCategory = SelectedCategory is "全部" or "收藏" ? "整活" : SelectedCategory;
        var added = 0;
        foreach (var path in paths)
        {
            try
            {
                if (!AudioProbe.IsSupported(path)) continue;
                var item = _libraryService.ImportSound(path, targetCategory);
                if (!_library.Categories.Contains(item.Category)) _library.Categories.Add(item.Category);
                if (string.IsNullOrWhiteSpace(item.Hotkey))
                    item.Hotkey = HotkeyFormatter.ToStorage(FindFreeHotkey());
                _library.Sounds.Add(item);
                AllSounds.Insert(0, new SoundItemViewModel(item, this));
                added++;
            }
            catch (Exception ex)
            {
                Log.Error($"导入音效失败: {path}", ex);
                ShowToast($"导入失败：{Path.GetFileName(path)}（{ex.Message}）");
            }
        }
        if (added == 0) { ShowToast("没有导入新的音效"); return; }
        RefreshCategories();
        RefreshFilters();
        ApplyHotkeys();
        SaveLibrary();
        ShowToast($"已导入 {added} 个音效");
    }

    public void ImportBgmFiles(IEnumerable<string> paths)
    {
        var added = 0;
        foreach (var path in paths)
        {
            try
            {
                if (!AudioProbe.IsSupported(path)) continue;
                if (_library.BgmTracks.Any(t => string.Equals(t.FilePath, path, StringComparison.OrdinalIgnoreCase))) continue;
                var track = _libraryService.ImportBgm(path);
                _library.BgmTracks.Add(track);
                BgmTracks.Add(new BgmTrackViewModel(track, this));
                added++;
            }
            catch (Exception ex)
            {
                Log.Error($"导入 BGM 失败: {path}", ex);
            }
        }
        if (added == 0) { ShowToast("没有添加新的音乐"); return; }
        OnPropertyChanged(nameof(HasNoBgm));
        SaveLibrary();
        ShowToast($"已添加 {added} 首 BGM");
    }

    public void ImportBgmFolder(string folder)
    {
        var files = Directory.EnumerateFiles(folder, "*.*", SearchOption.AllDirectories)
            .Where(AudioProbe.IsSupported);
        ImportBgmFiles(files);
    }

    private HotkeyGesture? FindFreeHotkey()
    {
        var used = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var (_, text) in _config.GlobalHotkeys)
        {
            var g = HotkeyFormatter.FromText(text);
            if (g is not null && !g.IsEmpty) used.Add(HotkeyFormatter.ToStorage(g));
        }
        foreach (var sound in AllSounds)
        {
            var g = HotkeyFormatter.FromStorage(sound.Model.Hotkey);
            if (g is not null && !g.IsEmpty) used.Add(HotkeyFormatter.ToStorage(g));
        }

        var digits = new[] { "1", "2", "3", "4", "5", "6", "7", "8", "9", "0" };
        foreach (var digit in digits)
        {
            var g = HotkeyFormatter.FromText($"Ctrl+Alt+{digit}");
            if (g is not null && !used.Contains(HotkeyFormatter.ToStorage(g))) return g;
        }
        foreach (var digit in digits)
        {
            var g = HotkeyFormatter.FromText($"Ctrl+Alt+Shift+{digit}");
            if (g is not null && !used.Contains(HotkeyFormatter.ToStorage(g))) return g;
        }
        for (var i = 1; i <= 12; i++)
        {
            var g = HotkeyFormatter.FromText($"Ctrl+Alt+F{i}");
            if (g is not null && !used.Contains(HotkeyFormatter.ToStorage(g))) return g;
        }
        return null;
    }

    public void SoundVolumeChanged(SoundItemViewModel sound) => _engine.Sounds.UpdateVolume(sound.Model);

    public void SaveLibrary()
    {
        _libraryService.Save(_library);
    }

    public void SaveLibrarySoon()
    {
        _saveTimer?.Stop();
        _saveTimer?.Start();
    }

    public void SaveConfigSoon()
    {
        _saveTimer?.Stop();
        _saveTimer?.Start();
    }

    private void SaveAllNow()
    {
        _configService.Save(_config);
        _libraryService.Save(_library);
    }

    private void RefreshCategories()
    {
        var current = SelectedCategory;
        foreach (var category in _library.Categories)
            if (!Categories.Contains(category)) Categories.Add(category);
        if (!Categories.Contains(current)) SelectedCategory = "全部";
        OnPropertyChanged(nameof(Categories));
    }

    public void EditSound(SoundItemViewModel sound) => EditSoundRequested?.Invoke(sound);
    public void BindHotkey(SoundItemViewModel sound) => BindHotkeyRequested?.Invoke(sound);
    public void ChooseColor(SoundItemViewModel sound) => ChooseColorRequested?.Invoke(sound);
    public void RenameSound(SoundItemViewModel sound) => RenameSoundRequested?.Invoke(sound);

    public void SetSoundColor(SoundItemViewModel sound, string colorHex)
    {
        try
        {
            var color = (System.Windows.Media.Color)System.Windows.Media.ColorConverter.ConvertFromString(colorHex);
            sound.Model.Color = $"#{color.R:X2}{color.G:X2}{color.B:X2}";
            sound.RefreshFromModel();
            SaveLibrary();
        }
        catch
        {
            ShowToast("颜色格式不正确");
        }
    }

    public void DeleteSound(SoundItemViewModel sound)
    {
        var result = MessageBox.Show($"确定要删除“{sound.Name}”吗？\n\n会从媒体库移除，并删除工具复制的音频文件。", "删除音效",
            MessageBoxButton.OKCancel, MessageBoxImage.Warning);
        if (result != MessageBoxResult.OK) return;
        _engine.Sounds.Stop(sound.Model.Id);
        try
        {
            if (sound.Model.FilePath.StartsWith(AppPaths.Sounds, StringComparison.OrdinalIgnoreCase) && File.Exists(sound.Model.FilePath))
                File.Delete(sound.Model.FilePath);
            if (!string.IsNullOrWhiteSpace(sound.Model.ProcessedPath) && File.Exists(sound.Model.ProcessedPath))
                File.Delete(sound.Model.ProcessedPath);
        }
        catch (Exception ex)
        {
            Log.Warn($"删除音频文件失败: {ex.Message}");
        }
        _library.Sounds.Remove(sound.Model);
        AllSounds.Remove(sound);
        RefreshFilters();
        ApplyHotkeys();
        SaveLibrary();
        ShowToast("已删除音效");
    }

    public void ClearHotkey(SoundItemViewModel sound)
    {
        sound.SetHotkey(null);
        ShowToast("已清除快捷键");
    }

    public void ToggleFavorite(SoundItemViewModel sound)
    {
        sound.IsFavorite = !sound.IsFavorite;
        RefreshFilters();
    }

    public void CycleColor(SoundItemViewModel sound)
    {
        var palette = new[] { "#3B82F6", "#22C55E", "#EF4444", "#60A5FA", "#4ADE80", "#F87171" };
        var index = Array.IndexOf(palette, sound.Model.Color);
        sound.Model.Color = palette[(index + 1) % palette.Length];
        sound.RefreshFromModel();
        SaveLibrary();
    }

    public void RemoveBgm(BgmTrackViewModel track)
    {
        var wasCurrent = string.Equals(track.Model.FilePath, CurrentBgmPath, StringComparison.OrdinalIgnoreCase);
        _library.BgmTracks.Remove(track.Model);
        BgmTracks.Remove(track);
        if (wasCurrent)
        {
            StopBgm();
            CurrentBgmPath = string.Empty;
            BgmTitle = "还没有播放音乐";
        }
        OnPropertyChanged(nameof(HasNoBgm));
        SaveLibrary();
        ShowToast("已从列表移除 BGM（不会删除原文件）");
    }

    public void OpenAppData()
    {
        try
        {
            System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(AppPaths.Root) { UseShellExecute = true });
            AppDataOpened?.Invoke();
        }
        catch (Exception ex) { ShowToast($"打开目录失败：{ex.Message}"); }
    }

    public void OpenInstaller()
    {
        try
        {
            var status = _engine.Devices.DetectVirtualCable();
            new VirtualCableService().LaunchInstaller(status.InstallerPath);
        }
        catch (Exception ex)
        {
            ShowToast($"启动安装程序失败：{ex.Message}");
        }
    }

    private async Task StartSystemCaptureAsync()
    {
        if (IsSystemCapturing)
        {
            StopSystemCapture();
            return;
        }
        if (AudioProcesses.Count == 0) RefreshProcesses();
        if (SelectedProcess is null)
        {
            ShowToast("没有找到正在播放声音的程序，先打开浏览器或音乐软件");
            return;
        }
        SystemCaptureStatus = "正在启动…";
        var ok = await _engine.StartSystemProcessAsync(SelectedProcess);
        IsSystemCapturing = ok;
        SystemCaptureStatus = ok ? $"正在采集：{SelectedProcess.ProcessName}" : "启动失败";
        OnPropertyChanged(nameof(SystemCaptureStatus));
    }

    public void StopSystemCapture()
    {
        _engine.StopSystem();
        IsSystemCapturing = false;
        SystemCaptureStatus = "未开启";
    }

    private void StartSystemDeviceCapture()
    {
        if (IsSystemCapturing) { StopSystemCapture(); return; }
        var device = SelectedSystemDevice ?? SystemDevices.FirstOrDefault();
        if (device is null)
        {
            ShowToast("没有可用的输出设备");
            return;
        }
        var ok = _engine.StartSystemDevice(device);
        IsSystemCapturing = ok;
        SystemCaptureStatus = ok ? $"正在采集整设备：{device.Name}" : "启动失败";
    }

    private async Task ExportPackAsync()
    {
        if (AllSounds.Count == 0) { ShowToast("还没有音效可以导出"); return; }
        var dialog = new SaveFileDialog
        {
            Title = "导出音效包",
            Filter = "MicBoard 音效包 (*.mbpack)|*.mbpack",
            FileName = $"MicBoard_Pack_{DateTime.Now:MMdd}.mbpack"
        };
        if (dialog.ShowDialog() != true) return;
        try
        {
            await _packService.ExportAsync(AllSounds.Select(s => s.Model), dialog.FileName, "我的音效包");
            ShowToast("音效包导出完成");
        }
        catch (Exception ex)
        {
            ShowToast($"导出失败：{ex.Message}");
        }
    }

    private async Task ImportPackAsync()
    {
        var dialog = new OpenFileDialog
        {
            Title = "导入音效包",
            Filter = "MicBoard 音效包 (*.mbpack;*.zip)|*.mbpack;*.zip"
        };
        if (dialog.ShowDialog() != true) return;
        try
        {
            var result = await _packService.ImportAsync(dialog.FileName);
            AddImportedPack(result);
        }
        catch (Exception ex)
        {
            ShowToast($"导入音效包失败：{ex.Message}");
        }
    }

    public void AddImportedPack(SoundPackService.ImportResult result)
    {
        foreach (var item in result.Sounds)
        {
            if (!_library.Categories.Contains(item.Category)) _library.Categories.Add(item.Category);
            item.Hotkey = HotkeyFormatter.ToStorage(FindFreeHotkey());
            _library.Sounds.Add(item);
            AllSounds.Insert(0, new SoundItemViewModel(item, this));
        }
        RefreshCategories();
        RefreshFilters();
        ApplyHotkeys();
        SaveLibrary();
        ShowToast($"已从「{result.PackName}」导入 {result.Sounds.Count} 个音效");
    }

    private async Task ImportStarterPackAsync()
    {
        var candidates = new[]
        {
            Path.Combine(AppContext.BaseDirectory, "Assets", "Starter.mbpack"),
            Path.Combine(AppContext.BaseDirectory, "Starter.mbpack"),
            Path.Combine(AppContext.BaseDirectory, "示例音效包", "Starter.mbpack")
        };
        var path = candidates.FirstOrDefault(File.Exists);
        if (path is null)
        {
            ShowToast("没有找到示例音效包，请手动导入音频文件");
            return;
        }
        try
        {
            var result = await _packService.ImportAsync(path);
            AddImportedPack(result);
            OnPropertyChanged(nameof(SoundStats));
            if (FilteredSounds.Count > 0) PlaySound(FilteredSounds[0]);
        }
        catch (Exception ex)
        {
            ShowToast($"导入示例音效失败：{ex.Message}");
        }
    }

    private void SetSection(string? section)
    {
        CurrentSection = section switch { "bgm" => 1, "system" => 2, _ => 0 };
    }

    private void OnTimerTick(object? sender, EventArgs e)
    {
        if (_disposed) return;
        _tickCounter++;
        var mic = _engine.Mixer.MicPeak;
        var output = _engine.Mixer.OutputPeak;
        MicPeak = Math.Max(mic, MicPeak * 0.82);
        OutputPeak = Math.Max(output, OutputPeak * 0.82);

        if (_engine.Bgm.IsPlaying)
        {
            IsBgmPlaying = true;
            IsBgmPaused = false;
        }
        else if (_engine.Bgm.IsPaused)
        {
            IsBgmPlaying = false;
            IsBgmPaused = true;
        }
        else if (IsBgmPlaying)
        {
            IsBgmPlaying = false;
            IsBgmPaused = false;
        }

        if (_tickCounter % 4 == 0)
        {
            if (!IsSeekingBgm)
            {
                BgmPositionSeconds = _engine.Bgm.Position.TotalSeconds;
                OnPropertyChanged(nameof(BgmProgress));
            }
            BgmDurationSeconds = _engine.Bgm.Duration.TotalSeconds;
            OnPropertyChanged(nameof(LatencyText));
            foreach (var sound in AllSounds)
            {
                var playing = _engine.Sounds.IsPlaying(sound.Model.Id);
                if (sound.IsPlaying != playing) sound.IsPlaying = playing;
            }
        }
    }

    private void UpdateSoundPlaying(string id)
    {
        var sound = AllSounds.FirstOrDefault(s => s.Model.Id == id);
        if (sound is null) return;
        sound.IsPlaying = _engine.Sounds.IsPlaying(id);
    }

    public void ShowToast(string message)
    {
        Log.Info(message);
        Toast?.Invoke(message);
    }

    private static void Dispatch(Action action)
    {
        var app = Application.Current;
        if (app?.Dispatcher is null || app.Dispatcher.CheckAccess()) action();
        else app.Dispatcher.BeginInvoke(action);
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        _timer.Stop();
        _saveTimer.Stop();
        SaveAllNow();
        _hotkeys.Pressed -= OnHotkeyPressed;
        _preview.Dispose();
    }
}

public sealed class GlobalHotkeyViewModel : ObservableObject
{
    private readonly MainViewModel _owner;
    private HotkeyGesture? _gesture;
    private bool _hasConflict;

    public GlobalHotkeyViewModel(string actionKey, string label, HotkeyGesture? gesture, MainViewModel owner)
    {
        ActionKey = actionKey;
        Label = label;
        _gesture = gesture;
        _owner = owner;
        EditCommand = new RelayCommand(() => _owner.RequestEditGlobalHotkey(this));
        ClearCommand = new RelayCommand(() => _owner.SetGlobalHotkey(ActionKey, null));
    }

    public string ActionKey { get; }
    public string Label { get; }
    public HotkeyGesture? Gesture
    {
        get => _gesture;
        set
        {
            if (Set(ref _gesture, value)) OnPropertyChanged(nameof(Display));
        }
    }
    public string Display => HotkeyFormatter.Format(_gesture);
    public bool HasConflict { get => _hasConflict; set => Set(ref _hasConflict, value); }
    public ICommand EditCommand { get; }
    public ICommand ClearCommand { get; }

    public void SetGesture(HotkeyGesture? gesture)
    {
        _gesture = gesture;
        OnPropertyChanged(nameof(Display));
    }
}
