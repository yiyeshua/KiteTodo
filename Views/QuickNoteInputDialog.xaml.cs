// ============================================================================
// QuickNoteInputDialog.xaml.cs — 轻量记事本的重命名输入框
// ============================================================================

using System.Windows;
using System.Windows.Controls;

namespace KiteTodo.Views;

/// <summary>简单的文本输入对话框，用于重命名笔记或文件夹</summary>
public partial class QuickNoteInputDialog : Window
{
    /// <summary>用户输入并确认的文本</summary>
    public string InputText { get; private set; } = string.Empty;

    public QuickNoteInputDialog(string title, string initialText)
    {
        InitializeComponent();
        Title = title;
        NameBox.Text = initialText;
        Loaded += (_, _) =>
        {
            NameBox.Focus();
            NameBox.SelectAll();
        };
    }

    private void OnOk(object sender, RoutedEventArgs e)
    {
        InputText = NameBox.Text.Trim();
        if (InputText.Length == 0)
        {
            MessageBox.Show("名称不能为空", Title, MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }

        DialogResult = true;
        Close();
    }
}
