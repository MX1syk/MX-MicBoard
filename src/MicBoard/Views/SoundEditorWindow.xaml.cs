using System.IO;
using System.Windows;
using System.Windows.Input;
using MicBoard.Audio;
using MicBoard.ViewModels;

namespace MicBoard.Views;

public partial class SoundEditorWindow : Window
{
    private readonly MainViewModel _viewModel;
    private readonly SoundItemViewModel _sound;
    private CachedSound? _original;
    private bool _loading = true;
    private string? _previewPath;

    public SoundEditorWindow(MainViewModel viewModel, SoundItemViewModel sound)
    {
        _viewModel = viewModel;
        _sound = sound;
        InitializeComponent();
        SoundNameText.Text = sound.Name;
        Loaded += (_, _) => LoadSound();
        Closed += (_, _) => CleanupPreview();
    }

    private void LoadSound()
    {
        try
        {
            StatusText.Text = "正在读取音频…";
            _loading = true;
            _original = CachedSound.Load(_sound.Model.FilePath);
            var duration = _original.Duration.TotalSeconds;
            Waveform.Peaks = WaveformPeaks.Build(_original, 1600);

            var start = duration > 0 ? Math.Clamp(_sound.Model.TrimStartSeconds / duration, 0, 0.999) : 0;
            var end = duration > 0 && _sound.Model.TrimEndSeconds > 0 ? Math.Clamp(_sound.Model.TrimEndSeconds / duration, 0.001, 1) : 1;
            if (end <= start) end = Math.Min(1, start + 0.001);
            Waveform.StartFraction = start;
            Waveform.EndFraction = end;

            FadeInSlider.Value = Math.Clamp(_sound.Model.FadeInSeconds, 0, 3);
            FadeOutSlider.Value = Math.Clamp(_sound.Model.FadeOutSeconds, 0, 3);
            PitchSlider.Value = Math.Clamp(_sound.Model.PitchSemitones, -12, 12);
            NormalizeCheck.IsChecked = _sound.Model.Normalize;

            OriginalDurationText.Text = FormatTime(duration);
            StatusText.Text = "拖动波形两端的手柄裁剪，右侧调整效果";
        }
        catch (Exception ex)
        {
            Log.Error("打开音效编辑器失败", ex);
            MessageBox.Show(this, $"读取音频失败：{ex.Message}", "MicBoard", MessageBoxButton.OK, MessageBoxImage.Error);
            Close();
        }
        finally
        {
            _loading = false;
            UpdateLabels();
        }
    }

    private void UpdateLabels()
    {
        if (_original is null) return;
        var total = _original.Duration.TotalSeconds;
        var start = Waveform.StartFraction * total;
        var end = Waveform.EndFraction * total;
        var kept = Math.Max(0, end - start);
        var ratio = Math.Pow(2, PitchSlider.Value / 12.0);
        var output = kept / Math.Max(0.01, ratio);
        SelectionStartText.Text = FormatTime(start);
        SelectionEndText.Text = FormatTime(end);
        KeptDurationText.Text = FormatTime(kept);
        OutputDurationText.Text = FormatTime(output);
        FadeInValueText.Text = $"{FadeInSlider.Value:0.00} s";
        FadeOutValueText.Text = $"{FadeOutSlider.Value:0.00} s";
        PitchValueText.Text = $"{PitchSlider.Value:+0;-0;0} st";
    }

    private static string FormatTime(double seconds)
    {
        if (seconds < 0) seconds = 0;
        return seconds >= 3600 ? TimeSpan.FromSeconds(seconds).ToString(@"h\:mm\:ss") : TimeSpan.FromSeconds(seconds).ToString(@"m\:ss");
    }

    private SoundEditOptions BuildOptions()
    {
        if (_original is null) return new SoundEditOptions();
        var total = _original.Duration.TotalSeconds;
        var endFraction = Waveform.EndFraction;
        return new SoundEditOptions
        {
            TrimStartSeconds = Waveform.StartFraction * total,
            TrimEndSeconds = endFraction >= 0.9999 ? 0 : endFraction * total,
            FadeInSeconds = FadeInSlider.Value,
            FadeOutSeconds = FadeOutSlider.Value,
            PitchSemitones = PitchSlider.Value,
            Normalize = NormalizeCheck.IsChecked == true
        };
    }

    private void Waveform_SelectionChanged(object? sender, EventArgs e)
    {
        if (_loading) return;
        UpdateLabels();
    }

    private void FadeSlider_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (_loading) return;
        UpdateLabels();
    }

    private void PitchSlider_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (_loading) return;
        UpdateLabels();
    }

    private void Preview_Click(object sender, RoutedEventArgs e)
    {
        if (_original is null) return;
        try
        {
            Mouse.OverrideCursor = Cursors.Wait;
            _viewModel.Preview.Stop();
            CleanupPreview();
            var options = BuildOptions();
            var (path, _) = SoundEditorProcessor.Render(_sound.Model.FilePath, "preview_" + _sound.Model.Id, options);
            _previewPath = path;
            _viewModel.Preview.Play(path);
            StatusText.Text = "正在试听当前效果（只在本机播放）";
        }
        catch (Exception ex)
        {
            StatusText.Text = $"试听失败：{ex.Message}";
        }
        finally
        {
            Mouse.OverrideCursor = null;
        }
    }

    private void Save_Click(object sender, RoutedEventArgs e)
    {
        if (_original is null) return;
        try
        {
            SaveButton.IsEnabled = false;
            Mouse.OverrideCursor = Cursors.Wait;
            _viewModel.Preview.Stop();
            var options = BuildOptions();
            var isDefault = options.TrimStartSeconds <= 0.001 &&
                            options.TrimEndSeconds <= 0.001 &&
                            options.FadeInSeconds <= 0.001 &&
                            options.FadeOutSeconds <= 0.001 &&
                            Math.Abs(options.PitchSemitones) < 0.001 &&
                            !options.Normalize;

            var oldPath = _sound.Model.ProcessedPath;
            if (isDefault)
            {
                _sound.Model.ProcessedPath = null;
                _sound.Model.DurationSeconds = _original.Duration.TotalSeconds;
            }
            else
            {
                var (path, duration) = SoundEditorProcessor.Render(_sound.Model.FilePath, _sound.Model.Id, options);
                _sound.Model.ProcessedPath = path;
                _sound.Model.DurationSeconds = duration;
            }

            _sound.Model.TrimStartSeconds = options.TrimStartSeconds;
            _sound.Model.TrimEndSeconds = options.TrimEndSeconds;
            _sound.Model.FadeInSeconds = options.FadeInSeconds;
            _sound.Model.FadeOutSeconds = options.FadeOutSeconds;
            _sound.Model.PitchSemitones = options.PitchSemitones;
            _sound.Model.Normalize = options.Normalize;

            _viewModel.Engine.Sounds.Invalidate(_sound.Model.FilePath);
            if (!string.IsNullOrWhiteSpace(_sound.Model.ProcessedPath))
                _viewModel.Engine.Sounds.Invalidate(_sound.Model.ProcessedPath);
            if (!string.IsNullOrWhiteSpace(oldPath) && !string.Equals(oldPath, _sound.Model.ProcessedPath, StringComparison.OrdinalIgnoreCase))
            {
                try { if (File.Exists(oldPath)) File.Delete(oldPath); } catch { }
            }
            _sound.RefreshFromModel();
            _viewModel.SaveLibrary();
            _viewModel.RefreshFilters();
            DialogResult = true;
        }
        catch (Exception ex)
        {
            Log.Error("保存音效编辑失败", ex);
            MessageBox.Show(this, $"保存失败：{ex.Message}", "MicBoard", MessageBoxButton.OK, MessageBoxImage.Error);
            SaveButton.IsEnabled = true;
        }
        finally
        {
            Mouse.OverrideCursor = null;
        }
    }

    private void Restore_Click(object sender, RoutedEventArgs e)
    {
        var result = MessageBox.Show(this, "恢复原声会删除当前编辑生成的缓存文件，确定吗？", "MicBoard", MessageBoxButton.OKCancel, MessageBoxImage.Question);
        if (result != MessageBoxResult.OK) return;
        try
        {
            _viewModel.Preview.Stop();
            var oldPath = _sound.Model.ProcessedPath;
            _sound.Model.ProcessedPath = null;
            _sound.Model.TrimStartSeconds = 0;
            _sound.Model.TrimEndSeconds = 0;
            _sound.Model.FadeInSeconds = 0;
            _sound.Model.FadeOutSeconds = 0;
            _sound.Model.PitchSemitones = 0;
            _sound.Model.Normalize = false;
            if (_original is not null) _sound.Model.DurationSeconds = _original.Duration.TotalSeconds;
            if (!string.IsNullOrWhiteSpace(oldPath))
            {
                try { if (File.Exists(oldPath)) File.Delete(oldPath); } catch { }
            }
            _viewModel.Engine.Sounds.Invalidate(_sound.Model.FilePath);
            _sound.RefreshFromModel();
            _viewModel.SaveLibrary();
            DialogResult = true;
        }
        catch (Exception ex)
        {
            MessageBox.Show(this, $"恢复原声失败：{ex.Message}", "MicBoard", MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    private void Cancel_Click(object sender, RoutedEventArgs e)
    {
        _viewModel.Preview.Stop();
        Close();
    }

    private void Header_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        try { DragMove(); } catch { }
    }

    private void CleanupPreview()
    {
        try { _viewModel.Preview.Stop(); } catch { }
        if (string.IsNullOrWhiteSpace(_previewPath)) return;
        try { if (File.Exists(_previewPath)) File.Delete(_previewPath); } catch { }
        _previewPath = null;
    }
}
