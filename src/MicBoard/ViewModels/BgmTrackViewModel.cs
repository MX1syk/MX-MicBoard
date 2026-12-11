using System.IO;
using System.Windows.Input;
using MicBoard.Models;

namespace MicBoard.ViewModels;

public sealed class BgmTrackViewModel : ObservableObject
{
    private readonly MainViewModel _owner;
    private bool _isCurrent;

    public BgmTrackViewModel(BgmTrack model, MainViewModel owner)
    {
        Model = model;
        _owner = owner;
        PlayCommand = new RelayCommand(() => _owner.PlayBgm(this));
        RemoveCommand = new RelayCommand(() => _owner.RemoveBgm(this));
        _isCurrent = string.Equals(owner.CurrentBgmPath, model.FilePath, StringComparison.OrdinalIgnoreCase);
    }

    public BgmTrack Model { get; }
    public ICommand PlayCommand { get; }
    public ICommand RemoveCommand { get; }
    public string Title => Model.Title;
    public string DurationDisplay => Model.DurationDisplay;
    public bool IsMissing => Model.IsMissing;

    public bool IsCurrent
    {
        get => _isCurrent;
        set => Set(ref _isCurrent, value);
    }

    public void RefreshFromModel()
    {
        OnPropertyChanged(nameof(Title));
        OnPropertyChanged(nameof(DurationDisplay));
        OnPropertyChanged(nameof(IsMissing));
    }
}
