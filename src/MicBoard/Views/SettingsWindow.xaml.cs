using System.Windows;
using System.Windows.Input;
using MicBoard.ViewModels;

namespace MicBoard.Views;

public partial class SettingsWindow : Window
{
    private readonly MainViewModel _viewModel;

    public SettingsWindow(MainViewModel viewModel)
    {
        InitializeComponent();
        _viewModel = viewModel;
        DataContext = viewModel;
        Loaded += (_, _) => NavList.SelectedIndex = 0;
        PreviewKeyDown += (_, e) =>
        {
            if (e.Key == Key.Escape) Close();
        };
    }

    private void NavList_SelectionChanged(object sender, System.Windows.Controls.SelectionChangedEventArgs e)
    {
        if (SectionDevices is null) return;
        var index = NavList.SelectedIndex;
        SectionDevices.Visibility = index == 0 ? Visibility.Visible : Visibility.Collapsed;
        SectionAudio.Visibility = index == 1 ? Visibility.Visible : Visibility.Collapsed;
        SectionHotkeys.Visibility = index == 2 ? Visibility.Visible : Visibility.Collapsed;
        SectionLibrary.Visibility = index == 3 ? Visibility.Visible : Visibility.Collapsed;
        SectionAbout.Visibility = index == 4 ? Visibility.Visible : Visibility.Collapsed;
    }

    private void Header_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        try { DragMove(); } catch { }
    }

    private void Close_Click(object sender, RoutedEventArgs e) => Close();

    private void RestartAdmin_Click(object sender, RoutedEventArgs e) => _viewModel.RestartAsAdministrator();

    private void OpenLogs_Click(object sender, RoutedEventArgs e) => _viewModel.OpenLogFolder();
}
