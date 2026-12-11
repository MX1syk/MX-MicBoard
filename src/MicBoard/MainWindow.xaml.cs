using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Threading;
using Microsoft.Win32;
using MicBoard.Audio;
using MicBoard.ViewModels;
using MicBoard.Views;

namespace MicBoard;

public partial class MainWindow : Window
{
    private readonly MainViewModel _viewModel;
    private readonly DispatcherTimer _toastTimer;
    private SettingsWindow? _settingsWindow;
    private SetupWindow? _setupWindow;
    private MiniBarWindow? _miniBar;
    private bool _bgmSeeking;

    public MainWindow(MainViewModel viewModel)
    {
        InitializeComponent();
        _viewModel = viewModel;
        DataContext = viewModel;

        _viewModel.AddSoundsRequested += AddSoundsDialog;
        _viewModel.AddBgmRequested += AddBgmDialog;
        _viewModel.AddBgmFolderRequested += AddBgmFolderDialog;
        _viewModel.EditSoundRequested += OpenSoundEditor;
        _viewModel.BindHotkeyRequested += BindSoundHotkey;
        _viewModel.ChooseColorRequested += ChooseSoundColor;
        _viewModel.RenameSoundRequested += RenameSoundCard;
        _viewModel.OpenSettingsRequested += OpenSettings;
        _viewModel.OpenSetupRequested += () => OpenSetup(false);
        _viewModel.GlobalHotkeyEditRequested += EditGlobalHotkey;
        _viewModel.Toast += ShowToast;

        _toastTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(2.6) };
        _toastTimer.Tick += (_, _) => HideToast();

        Loaded += OnLoaded;
        Closing += OnClosing;
    }

    public bool ForceClose { get; set; }

    private void OnLoaded(object sender, RoutedEventArgs e)
    {
        if (_viewModel.Config.MiniBarVisible) ShowMiniBar(true);
        _viewModel.RefreshDevices();
        _viewModel.RefreshCableStatus();
    }

    private void OnClosing(object? sender, System.ComponentModel.CancelEventArgs e)
    {
        if (ForceClose) return;
        if (_viewModel.Config.MinimizeToTray)
        {
            e.Cancel = true;
            Hide();
            if (_miniBar is not null)
            {
                // 主窗口隐藏时迷你条继续保留，方便游戏里控制
            }
        }
    }

    public void ShowToast(string message)
    {
        Dispatcher.Invoke(() =>
        {
            ToastText.Text = message;
            ToastBorder.Visibility = Visibility.Visible;
            ToastBorder.BeginAnimation(OpacityProperty, new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(120)));
            if (ToastBorder.RenderTransform is TranslateTransform transform)
                transform.BeginAnimation(System.Windows.Media.TranslateTransform.YProperty, new DoubleAnimation(8, 0, TimeSpan.FromMilliseconds(150)));
            _toastTimer.Stop();
            _toastTimer.Start();
        });
    }

    private void HideToast()
    {
        _toastTimer.Stop();
        var fade = new DoubleAnimation(1, 0, TimeSpan.FromMilliseconds(220));
        fade.Completed += (_, _) => ToastBorder.Visibility = Visibility.Collapsed;
        ToastBorder.BeginAnimation(OpacityProperty, fade);
    }

    public void OpenSettings()
    {
        if (_settingsWindow is { IsVisible: true })
        {
            _settingsWindow.Activate();
            return;
        }
        _settingsWindow = new SettingsWindow(_viewModel) { Owner = this };
        _settingsWindow.Closed += (_, _) => _settingsWindow = null;
        _settingsWindow.Show();
    }

    public void OpenSetup(bool firstRun = false)
    {
        if (_setupWindow is { IsVisible: true })
        {
            _setupWindow.Activate();
            return;
        }
        _setupWindow = new SetupWindow(_viewModel, firstRun) { Owner = this };
        _setupWindow.Closed += (_, _) =>
        {
            _setupWindow = null;
            _viewModel.RefreshDevices();
            _viewModel.RefreshCableStatus();
        };
        _setupWindow.ShowDialog();
    }

    public void ToggleMiniBar()
    {
        if (_miniBar is { IsVisible: true })
        {
            HideMiniBar();
        }
        else
        {
            ShowMiniBar(true);
        }
    }

    private void ShowMiniBar(bool persist)
    {
        if (_miniBar is null)
        {
            _miniBar = new MiniBarWindow(_viewModel) { Owner = this };
            _miniBar.Closed += (_, _) =>
            {
                _miniBar = null;
                _viewModel.Config.MiniBarVisible = false;
            };
            _miniBar.Show();
            _miniBar.Left = Math.Clamp(_viewModel.Config.MiniBarLeft, 0, SystemParameters.VirtualScreenWidth - _miniBar.Width);
            _miniBar.Top = Math.Clamp(_viewModel.Config.MiniBarTop, 0, SystemParameters.VirtualScreenHeight - _miniBar.Height);
        }
        _miniBar.Show();
        _miniBar.Activate();
        _viewModel.Config.MiniBarVisible = true;
        if (persist) _viewModel.SaveConfigSoon();
    }

    private void HideMiniBar()
    {
        if (_miniBar is null) return;
        _viewModel.Config.MiniBarVisible = false;
        _miniBar.Hide();
        _viewModel.SaveConfigSoon();
    }

    private void Minimize_Click(object sender, RoutedEventArgs e) => WindowState = WindowState.Minimized;

    private void Maximize_Click(object sender, RoutedEventArgs e)
        => WindowState = WindowState == WindowState.Maximized ? WindowState.Normal : WindowState.Maximized;

    private void Close_Click(object sender, RoutedEventArgs e)
    {
        if (_viewModel.Config.MinimizeToTray)
        {
            Hide();
        }
        else
        {
            ForceClose = true;
            Close();
        }
    }

    private void TitleBar_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (e.OriginalSource is DependencyObject source && FindAncestor<ButtonBase>(source) is not null) return;
        if (e.ClickCount == 2)
        {
            Maximize_Click(sender, e);
            return;
        }
        try { DragMove(); } catch { }
    }

    private static T? FindAncestor<T>(DependencyObject? source) where T : DependencyObject
    {
        while (source is not null)
        {
            if (source is T target) return target;
            source = System.Windows.Media.VisualTreeHelper.GetParent(source);
        }
        return null;
    }

    private void AddSoundsDialog()
    {
        var dialog = new OpenFileDialog
        {
            Title = "导入音效",
            Filter = "音频文件|*.mp3;*.wav;*.ogg;*.flac;*.m4a;*.aac;*.wma;*.aiff;*.aif|所有文件|*.*",
            Multiselect = true
        };
        if (dialog.ShowDialog(this) == true) _viewModel.ImportSoundFiles(dialog.FileNames);
    }

    private void AddBgmDialog()
    {
        var dialog = new OpenFileDialog
        {
            Title = "添加 BGM",
            Filter = "音频文件|*.mp3;*.wav;*.ogg;*.flac;*.m4a;*.aac;*.wma;*.aiff;*.aif|所有文件|*.*",
            Multiselect = true
        };
        if (dialog.ShowDialog(this) == true) _viewModel.ImportBgmFiles(dialog.FileNames);
    }

    private void AddBgmFolderDialog()
    {
        var dialog = new OpenFolderDialog { Title = "选择音乐文件夹" };
        if (dialog.ShowDialog(this) == true) _viewModel.ImportBgmFolder(dialog.FolderName);
    }

    private void OpenSoundEditor(SoundItemViewModel sound)
    {
        var editor = new SoundEditorWindow(_viewModel, sound) { Owner = this };
        editor.ShowDialog();
        sound.RefreshFromModel();
        _viewModel.RefreshFilters();
    }

    private void BindSoundHotkey(SoundItemViewModel sound)
    {
        var current = MicBoard.Models.HotkeyFormatter.FromStorage(sound.Model.Hotkey);
        var dialog = new HotkeyCaptureWindow(current) { Owner = this };
        if (dialog.ShowDialog() == true)
        {
            sound.SetHotkey(dialog.Gesture);
            if (dialog.Gesture is null) _viewModel.ShowToast("已清除快捷键");
            else if (sound.HotkeyError is not null) _viewModel.ShowToast($"{sound.HotkeyError}：{dialog.Gesture.Display}");
            else _viewModel.ShowToast($"{sound.Name} → {dialog.Gesture.Display}");
        }
    }

    private void ChooseSoundColor(SoundItemViewModel sound)
    {
        var dialog = new ColorPickerWindow(sound.Model.Color) { Owner = this };
        if (dialog.ShowDialog() == true)
        {
            _viewModel.SetSoundColor(sound, dialog.SelectedColor);
            _viewModel.ShowToast($"已更新「{sound.Name}」的卡片颜色");
        }
    }

    private void RenameSoundCard(SoundItemViewModel sound)
    {
        var dialog = new TextPromptWindow("重命名音效卡片", "输入新的音效名称，会显示在卡片和快捷键提示中。", sound.Name) { Owner = this };
        if (dialog.ShowDialog() != true) return;
        sound.SetName(dialog.Value);
        _viewModel.RefreshFilters();
        _viewModel.ShowToast($"已重命名为「{dialog.Value}」");
    }

    private void EditGlobalHotkey(GlobalHotkeyViewModel item)
    {
        var dialog = new HotkeyCaptureWindow(item.Gesture) { Owner = this };
        if (dialog.ShowDialog() == true)
        {
            _viewModel.SetGlobalHotkey(item.ActionKey, dialog.Gesture);
            var updated = _viewModel.GlobalHotkeys.FirstOrDefault(g => g.ActionKey == item.ActionKey);
            if (updated is not null) updated.SetGesture(dialog.Gesture);
            _viewModel.ShowToast(dialog.Gesture is null ? "已清除快捷键" : $"{item.Label} → {dialog.Gesture.Display}");
        }
    }

    private void BgmList_MouseDoubleClick(object sender, MouseButtonEventArgs e)
    {
        if (BgmList.SelectedItem is BgmTrackViewModel track)
            _viewModel.PlayBgm(track);
    }

    private void SoundCard_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (e.ClickCount < 2) return;
        if (e.OriginalSource is DependencyObject source && FindAncestor<ButtonBase>(source) is not null) return;
        if (sender is FrameworkElement { DataContext: SoundItemViewModel sound })
        {
            e.Handled = true;
            _viewModel.EditSound(sound);
        }
    }

    private void SoundCardMenu_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not DependencyObject source) return;
        var current = System.Windows.Media.VisualTreeHelper.GetParent(source);
        while (current is not null)
        {
            if (current is Border { ContextMenu: not null } border)
            {
                var menu = border.ContextMenu;
                menu.PlacementTarget = border;
                menu.Placement = System.Windows.Controls.Primitives.PlacementMode.Bottom;
                menu.IsOpen = true;
                e.Handled = true;
                return;
            }
            current = System.Windows.Media.VisualTreeHelper.GetParent(current);
        }
    }

    private void BgmSeek_PreviewMouseDown(object sender, MouseButtonEventArgs e)
    {
        _bgmSeeking = true;
        _viewModel.IsSeekingBgm = true;
    }

    private void BgmSeek_PreviewMouseUp(object sender, MouseButtonEventArgs e)
    {
        if (!_bgmSeeking) return;
        _bgmSeeking = false;
        var slider = sender as Slider;
        if (slider is not null) _viewModel.SeekBgm(slider.Value);
        _viewModel.IsSeekingBgm = false;
    }

    private void BgmSeek_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (!_bgmSeeking || sender is not Slider slider) return;
        _viewModel.BgmPositionSeconds = slider.Value;
    }

    private void Window_DragOver(object sender, DragEventArgs e)
    {
        if (e.Data.GetDataPresent(DataFormats.FileDrop))
        {
            e.Effects = DragDropEffects.Copy;
            e.Handled = true;
        }
    }

    private void Window_Drop(object sender, DragEventArgs e)
    {
        if (e.Data.GetData(DataFormats.FileDrop) is not string[] files) return;
        var audio = files.Where(File.Exists).Where(f => AudioProbe.IsSupported(f) || Path.GetExtension(f).Equals(".mbpack", StringComparison.OrdinalIgnoreCase)).ToList();
        var packs = audio.Where(f => Path.GetExtension(f).Equals(".mbpack", StringComparison.OrdinalIgnoreCase) || Path.GetExtension(f).Equals(".zip", StringComparison.OrdinalIgnoreCase)).ToList();
        if (packs.Count > 0)
        {
            _ = ImportPacksFromDrop(packs);
            return;
        }
        if (audio.Count == 0)
        {
            ShowToast("没有可导入的音频文件");
            return;
        }
        if (_viewModel.IsBgmView) _viewModel.ImportBgmFiles(audio);
        else _viewModel.ImportSoundFiles(audio);
    }

    private async Task ImportPacksFromDrop(IEnumerable<string> packs)
    {
        foreach (var pack in packs)
        {
            try
            {
                var service = new Services.SoundPackService();
                var result = await service.ImportAsync(pack);
                _viewModel.AddImportedPack(result);
            }
            catch (Exception ex)
            {
                ShowToast($"导入音效包失败：{ex.Message}");
            }
        }
    }
}
