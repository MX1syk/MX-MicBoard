using System.Diagnostics;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using MicBoard.Audio;
using MicBoard.Models;
using MicBoard.ViewModels;

namespace MicBoard.Views;

public partial class SetupWindow : Window
{
    private readonly MainViewModel _viewModel;
    private readonly bool _firstRun;
    private readonly VirtualCableService _cableService = new();
    private VirtualCableStatus _status = new();
    private int _step;

    public SetupWindow(MainViewModel viewModel, bool firstRun)
    {
        InitializeComponent();
        _viewModel = viewModel;
        _firstRun = firstRun;
        DataContext = viewModel;
        Loaded += (_, _) =>
        {
            UpdateCableStatus();
            ShowStep(0);
        };
        PreviewKeyDown += (_, e) => { if (e.Key == Key.Escape) Close(); };
    }

    private void ShowStep(int step)
    {
        _step = Math.Clamp(step, 0, 2);
        Step0.Visibility = _step == 0 ? Visibility.Visible : Visibility.Collapsed;
        Step1.Visibility = _step == 1 ? Visibility.Visible : Visibility.Collapsed;
        Step2.Visibility = _step == 2 ? Visibility.Visible : Visibility.Collapsed;

        var activeBrush = (Brush)FindResource("BlueBrush");
        var idleBrush = (Brush)FindResource("BorderStrongBrush");
        Dot0.Fill = _step == 0 ? activeBrush : idleBrush;
        Dot1.Fill = _step == 1 ? activeBrush : idleBrush;
        Dot2.Fill = _step == 2 ? activeBrush : idleBrush;

        BackButton.Visibility = _step > 0 ? Visibility.Visible : Visibility.Collapsed;
        NextButton.Visibility = _step < 2 ? Visibility.Visible : Visibility.Collapsed;
        FinishButton.Visibility = _step == 2 ? Visibility.Visible : Visibility.Collapsed;
    }

    private void UpdateCableStatus()
    {
        _status = _cableService.Detect();
        CableDot.Fill = (Brush)FindResource(_status.IsReady ? "GreenBrush" : "RedBrush");
        CableStatusText.Text = _status.StatusText;
        CableControlStatus(_status);
        InstallButton.IsEnabled = !string.IsNullOrWhiteSpace(_status.InstallerPath);
        TestButton.IsEnabled = _status.IsReady;
    }

    private void CableControlStatus(VirtualCableStatus status)
    {
        if (status.IsReady)
        {
            CableDetailText.Text = $"{status.RenderName}  →  {status.CaptureName}";
            CableDetailText.Foreground = (Brush)FindResource("TextSecondaryBrush");
        }
        else if (!string.IsNullOrWhiteSpace(status.RenderName))
        {
            CableDetailText.Text = $"检测到：{status.RenderName}。{(_status.PairKind == "VoiceMeeter" ? "请启动 Voicemeeter 并确认 VAIO 路由。" : "驱动可能未启用。")}";
            CableDetailText.Foreground = (Brush)FindResource("RedBrightBrush");
        }
        else
        {
            CableDetailText.Text = string.IsNullOrWhiteSpace(status.InstallerPath)
                ? "没有找到安装包，请点击“打开官方下载页”下载 VB-CABLE。"
                : $"安装包位置：{status.InstallerPath}";
            CableDetailText.Foreground = (Brush)FindResource("TextMutedBrush");
        }
    }

    private void SelectCableDevices()
    {
        if (!_status.IsReady) return;
        var output = _viewModel.OutputDevices.FirstOrDefault(d => d.Id == _status.RenderDeviceId);
        if (output is not null) _viewModel.SelectedOutputDevice = output;
        var mic = _viewModel.MicDevices.FirstOrDefault(d => d.IsDefault && !AudioDeviceService.IsVirtualName(d.Name))
                  ?? _viewModel.MicDevices.FirstOrDefault(d => !AudioDeviceService.IsVirtualName(d.Name));
        if (mic is not null) _viewModel.SelectedMicDevice = mic;
    }

    private void RefreshCable_Click(object sender, RoutedEventArgs e)
    {
        TestResultText.Text = "正在重新检测设备…";
        _viewModel.RefreshDevices();
        UpdateCableStatus();
        SelectCableDevices();
        TestResultText.Text = _status.IsReady ? "检测完成，可以运行回环测试。" : "还没有检测到 CABLE Input / CABLE Output。";
        TestResultText.Foreground = (Brush)FindResource(_status.IsReady ? "GreenBrightBrush" : "TextMutedBrush");
    }

    private void InstallCable_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            _cableService.LaunchInstaller(_status.InstallerPath);
            TestResultText.Text = "已启动安装程序。安装驱动后请重启电脑，再回来点击“重新检测”。";
            TestResultText.Foreground = (Brush)FindResource("BlueBrightBrush");
        }
        catch (Exception ex)
        {
            MessageBox.Show(this, $"启动安装程序失败：{ex.Message}\n\n请右键安装包，选择“以管理员身份运行”。", "MicBoard", MessageBoxButton.OK, MessageBoxImage.Warning);
        }
    }

    private void OpenDownload_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            Process.Start(new ProcessStartInfo("https://vb-audio.com/Cable/") { UseShellExecute = true });
        }
        catch (Exception ex)
        {
            MessageBox.Show(this, $"打开网页失败：{ex.Message}", "MicBoard", MessageBoxButton.OK, MessageBoxImage.Warning);
        }
    }

    private async void TestCable_Click(object sender, RoutedEventArgs e)
    {
        TestButton.IsEnabled = false;
        TestResultText.Text = "正在播放测试音并从 CABLE Output 回录…";
        TestResultText.Foreground = (Brush)FindResource("TextSecondaryBrush");
        try
        {
            var result = await _cableService.TestAsync(_status);
            TestResultText.Text = result.Message;
            TestResultText.Foreground = (Brush)FindResource(result.Success ? "GreenBrightBrush" : "RedBrightBrush");
        }
        catch (Exception ex)
        {
            TestResultText.Text = $"测试失败：{ex.Message}";
            TestResultText.Foreground = (Brush)FindResource("RedBrightBrush");
        }
        finally
        {
            TestButton.IsEnabled = _status.IsReady;
        }
    }

    private void Next_Click(object sender, RoutedEventArgs e)
    {
        if (_step == 1)
        {
            UpdateCableStatus();
            SelectCableDevices();
        }
        ShowStep(_step + 1);
    }

    private void Back_Click(object sender, RoutedEventArgs e) => ShowStep(_step - 1);

    private void Finish_Click(object sender, RoutedEventArgs e)
    {
        var outputIsVirtual = _viewModel.SelectedOutputDevice is not null &&
                              _viewModel.SelectedOutputDevice.Name.Contains("CABLE Input", StringComparison.OrdinalIgnoreCase);
        if (!outputIsVirtual)
        {
            var result = MessageBox.Show(this,
                "当前输出设备不是 CABLE Input，游戏里可能听不到音效。\n\n仍然完成吗？之后可以在“设置 → 设备”里改。",
                "MicBoard", MessageBoxButton.YesNo, MessageBoxImage.Question);
            if (result != MessageBoxResult.Yes) return;
        }
        _viewModel.Config.FirstRun = false;
        _viewModel.SaveConfigSoon();
        Close();
    }

    private void SetDefaultMic_Click(object sender, RoutedEventArgs e)
    {
        UpdateCableStatus();
        if (!_status.IsReady || string.IsNullOrWhiteSpace(_status.CaptureDeviceId))
        {
            MessageBox.Show(this, "还没有检测到 CABLE Output，请先安装 VB-CABLE 并重启。", "MicBoard",
                MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }
        var ok = DefaultDeviceService.SetDefaultCapture(_status.CaptureDeviceId);
        MessageBox.Show(this,
            ok ? "已把 CABLE Output 设为默认麦克风。\n\n游戏 / Discord 里也可以手动选择它。" : "设置默认麦克风失败，请在 Windows 声音设置中手动选择 CABLE Output。",
            "MicBoard", MessageBoxButton.OK, ok ? MessageBoxImage.Information : MessageBoxImage.Warning);
    }

    private void RestorePlayback_Click(object sender, RoutedEventArgs e)
    {
        _viewModel.RefreshDevices();
        var device = _viewModel.OutputDevices.FirstOrDefault(d => d.IsDefault && !AudioDeviceService.IsVirtualName(d.Name))
                     ?? _viewModel.OutputDevices.FirstOrDefault(d => !AudioDeviceService.IsVirtualName(d.Name));
        if (device is null)
        {
            MessageBox.Show(this, "没有找到可以恢复的耳机 / 扬声器设备，请打开 Windows 声音设置手动选择。", "MicBoard",
                MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }
        var ok = DefaultDeviceService.SetDefaultRender(device.Id);
        MessageBox.Show(this,
            ok ? $"已把默认播放设备恢复为：\n{device.Name}" : "恢复默认播放设备失败，请打开 Windows 声音设置手动选择。",
            "MicBoard", MessageBoxButton.OK, ok ? MessageBoxImage.Information : MessageBoxImage.Warning);
    }

    private void Header_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        try { DragMove(); } catch { }
    }

    private void Close_Click(object sender, RoutedEventArgs e)
    {
        if (_firstRun)
        {
            _viewModel.Config.FirstRun = false;
            _viewModel.SaveConfigSoon();
        }
        Close();
    }
}
