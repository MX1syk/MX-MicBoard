using System.IO;
using System.Windows.Input;
using MicBoard.Models;

namespace MicBoard.ViewModels;

public sealed class SoundItemViewModel : ObservableObject
{
    private readonly MainViewModel _owner;
    private bool _isPlaying;
    private bool _isMissing;
    private string? _hotkeyError;

    public SoundItemViewModel(SoundItem model, MainViewModel owner)
    {
        Model = model;
        _owner = owner;
        PlayCommand = new RelayCommand(() => _owner.ToggleSound(this));
        PreviewCommand = new RelayCommand(() => _owner.PreviewSound(this));
        EditCommand = new RelayCommand(() => _owner.EditSound(this));
        DeleteCommand = new RelayCommand(() => _owner.DeleteSound(this));
        BindHotkeyCommand = new RelayCommand(() => _owner.BindHotkey(this));
        ClearHotkeyCommand = new RelayCommand(() => _owner.ClearHotkey(this));
        ChooseColorCommand = new RelayCommand(() => _owner.ChooseColor(this));
        RenameCommand = new RelayCommand(() => _owner.RenameSound(this));
        ToggleFavoriteCommand = new RelayCommand(() => _owner.ToggleFavorite(this));
        CycleColorCommand = new RelayCommand(() => _owner.CycleColor(this));
        _isMissing = !File.Exists(model.PlaybackPath);
    }

    public SoundItem Model { get; }
    public ICommand PlayCommand { get; }
    public ICommand PreviewCommand { get; }
    public ICommand EditCommand { get; }
    public ICommand DeleteCommand { get; }
    public ICommand BindHotkeyCommand { get; }
    public ICommand ClearHotkeyCommand { get; }
    public ICommand ChooseColorCommand { get; }
    public ICommand RenameCommand { get; }
    public ICommand ToggleFavoriteCommand { get; }
    public ICommand CycleColorCommand { get; }

    public string Name => Model.Name;
    public string Category => Model.Category;
    public string ColorHex => Model.Color;
    public string DurationDisplay => Model.DurationDisplay;
    public bool IsEdited => Model.HasEdits;
    public bool IsMissing
    {
        get => _isMissing;
        set => Set(ref _isMissing, value);
    }

    public bool IsPlaying
    {
        get => _isPlaying;
        set
        {
            if (!Set(ref _isPlaying, value)) return;
            OnPropertyChanged(nameof(PlayGlyph));
            OnPropertyChanged(nameof(PlayTooltip));
        }
    }

    public string PlayGlyph => IsPlaying ? "\uE769" : "\uE768";
    public string PlayTooltip => IsPlaying ? "停止" : "播放";
    public string FavoriteGlyph => IsFavorite ? "\uE735" : "\uE734";

    public bool IsFavorite
    {
        get => Model.Favorite;
        set
        {
            if (Model.Favorite == value) return;
            Model.Favorite = value;
            OnPropertyChanged();
            OnPropertyChanged(nameof(FavoriteGlyph));
            _owner.SaveLibrary();
        }
    }

    public bool IsLooping
    {
        get => Model.Loop;
        set
        {
            if (Model.Loop == value) return;
            Model.Loop = value;
            OnPropertyChanged();
            _owner.SaveLibrary();
        }
    }

    public bool AllowOverlap
    {
        get => Model.AllowOverlap;
        set
        {
            if (Model.AllowOverlap == value) return;
            Model.AllowOverlap = value;
            OnPropertyChanged();
            _owner.SaveLibrary();
        }
    }

    public double Volume
    {
        get => Model.Volume;
        set
        {
            var clamped = Math.Clamp(value, 0, 1.5);
            if (Math.Abs(Model.Volume - clamped) < 0.0001) return;
            Model.Volume = (float)clamped;
            OnPropertyChanged();
            _owner.SoundVolumeChanged(this);
            _owner.SaveLibrarySoon();
        }
    }

    public string HotkeyDisplay
    {
        get
        {
            var gesture = HotkeyFormatter.FromStorage(Model.Hotkey);
            return gesture is null ? "未绑定" : gesture.Display;
        }
    }

    public bool HasHotkey => !string.IsNullOrWhiteSpace(Model.Hotkey);

    public string? HotkeyError
    {
        get => _hotkeyError;
        set
        {
            if (Set(ref _hotkeyError, value)) OnPropertyChanged(nameof(HasHotkeyError));
        }
    }

    public bool HasHotkeyError => !string.IsNullOrWhiteSpace(HotkeyError);

    public void SetHotkey(HotkeyGesture? gesture)
    {
        Model.Hotkey = HotkeyFormatter.ToStorage(gesture);
        HotkeyError = null;
        OnPropertyChanged(nameof(HotkeyDisplay));
        OnPropertyChanged(nameof(HasHotkey));
        _owner.ApplyHotkeys();
        _owner.SaveLibrary();
    }

    public void SetName(string name)
    {
        Model.Name = name;
        OnPropertyChanged(nameof(Name));
        _owner.SaveLibrary();
    }

    public void SetCategory(string category)
    {
        Model.Category = string.IsNullOrWhiteSpace(category) ? "整活" : category;
        OnPropertyChanged(nameof(Category));
        _owner.RefreshFilters();
        _owner.SaveLibrary();
    }

    public void RefreshFromModel()
    {
        _isMissing = !File.Exists(Model.PlaybackPath);
        OnPropertyChanged(nameof(Name));
        OnPropertyChanged(nameof(Category));
        OnPropertyChanged(nameof(ColorHex));
        OnPropertyChanged(nameof(DurationDisplay));
        OnPropertyChanged(nameof(IsEdited));
        OnPropertyChanged(nameof(IsMissing));
        OnPropertyChanged(nameof(HotkeyDisplay));
        OnPropertyChanged(nameof(HasHotkey));
        OnPropertyChanged(nameof(IsFavorite));
        OnPropertyChanged(nameof(FavoriteGlyph));
        OnPropertyChanged(nameof(IsLooping));
        OnPropertyChanged(nameof(AllowOverlap));
        OnPropertyChanged(nameof(Volume));
        OnPropertyChanged(nameof(PlayGlyph));
        OnPropertyChanged(nameof(PlayTooltip));
    }
}
