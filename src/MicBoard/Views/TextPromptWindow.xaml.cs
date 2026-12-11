using System.Windows;
using System.Windows.Input;

namespace MicBoard.Views;

public partial class TextPromptWindow : Window
{
    public TextPromptWindow(string title, string prompt, string initialValue)
    {
        InitializeComponent();
        Title = title;
        TitleText.Text = title;
        PromptText.Text = prompt;
        ValueBox.Text = initialValue;
        Loaded += (_, _) =>
        {
            ValueBox.Focus();
            ValueBox.SelectAll();
        };
        PreviewKeyDown += (_, e) =>
        {
            if (e.Key == Key.Escape) Cancel_Click(this, new RoutedEventArgs());
            else if (e.Key == Key.Enter) Save_Click(this, new RoutedEventArgs());
        };
    }

    public string Value { get; private set; } = string.Empty;

    private void Save_Click(object sender, RoutedEventArgs e)
    {
        var value = ValueBox.Text.Trim();
        if (string.IsNullOrWhiteSpace(value))
        {
            ErrorText.Text = "名称不能为空";
            return;
        }
        Value = value;
        DialogResult = true;
    }

    private void Cancel_Click(object sender, RoutedEventArgs e) => DialogResult = false;

    private void Header_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        try { DragMove(); } catch { }
    }
}
