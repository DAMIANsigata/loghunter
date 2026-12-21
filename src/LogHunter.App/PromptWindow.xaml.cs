using System.Windows;

namespace LogHunter.App;

public partial class PromptWindow : Window
{
    private PromptWindow(string title, string prompt, string? initial)
    {
        InitializeComponent();
        Title = title;
        PromptText.Text = prompt;
        InputBox.Text = initial ?? "";
        Loaded += (_, _) => { InputBox.Focus(); InputBox.SelectAll(); };
    }

    public static string? Ask(Window? owner, string title, string prompt, string? initial = null)
    {
        var window = new PromptWindow(title, prompt, initial);
        if (owner != null && owner.IsLoaded) window.Owner = owner;
        return window.ShowDialog() == true ? window.InputBox.Text : null;
    }

    private void Ok_Click(object sender, RoutedEventArgs e)
    {
        DialogResult = true;
        Close();
    }

    private void Cancel_Click(object sender, RoutedEventArgs e)
    {
        DialogResult = false;
        Close();
    }
}
