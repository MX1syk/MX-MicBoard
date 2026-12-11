using System.Windows;
using System.Windows.Input;
using MicBoard.ViewModels;

namespace MicBoard.Views;

public partial class MiniBarWindow : Window
{
    private readonly MainViewModel _viewModel;

    public MiniBarWindow(MainViewModel viewModel)
    {
        InitializeComponent();
        _viewModel = viewModel;
        DataContext = viewModel;
        Topmost = true;
        LocationChanged += (_, _) =>
        {
            if (WindowState == WindowState.Normal)
            {
                viewModel.Config.MiniBarLeft = Left;
                viewModel.Config.MiniBarTop = Top;
            }
        };
        Closing += (_, e) =>
        {
            if (Application.Current.MainWindow is MainWindow main && main.ForceClose) return;
            e.Cancel = true;
            Hide();
            viewModel.Config.MiniBarVisible = false;
            viewModel.SaveConfigSoon();
        };
    }

    private void Root_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (e.OriginalSource is DependencyObject source && FindAncestor<System.Windows.Controls.Primitives.ButtonBase>(source) is not null) return;
        try { DragMove(); } catch { }
    }

    private void Root_MouseLeftButtonUp(object sender, MouseButtonEventArgs e) => _viewModel.SaveConfigSoon();

    private static T? FindAncestor<T>(DependencyObject? source) where T : DependencyObject
    {
        while (source is not null)
        {
            if (source is T target) return target;
            source = System.Windows.Media.VisualTreeHelper.GetParent(source);
        }
        return null;
    }

    private void Expand_Click(object sender, RoutedEventArgs e)
    {
        if (Application.Current is App app) app.ShowMainWindow();
    }

    private void Close_Click(object sender, RoutedEventArgs e)
    {
        _viewModel.Config.MiniBarVisible = false;
        _viewModel.SaveConfigSoon();
        Hide();
    }
}
