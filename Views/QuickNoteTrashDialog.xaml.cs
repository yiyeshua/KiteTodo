// ============================================================================
// QuickNoteTrashDialog.xaml.cs — 轻量笔记回收站对话框
// 列出已删除条目，支持恢复、永久删除、清空。
// ============================================================================

using System;
using System.Windows;
using KiteTodo.Models;
using KiteTodo.Services;

namespace KiteTodo.Views;

public partial class QuickNoteTrashDialog : Window
{
    private readonly QuickNoteService _service = new();

    /// <summary>本次对话框是否发生过恢复操作，供调用方刷新目录树</summary>
    public bool HasRestored { get; private set; }

    public QuickNoteTrashDialog()
    {
        InitializeComponent();
        Reload();
    }

    private void Reload()
    {
        var items = _service.ListTrash();
        TrashList.ItemsSource = items;
        EmptyHint.Visibility = items.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
        TrashList.Visibility = items.Count == 0 ? Visibility.Collapsed : Visibility.Visible;
    }

    private QuickNoteTrashItem? SelectedItem => TrashList.SelectedItem as QuickNoteTrashItem;

    private void OnRestore(object sender, RoutedEventArgs e)
    {
        var item = SelectedItem;
        if (item == null)
        {
            StatusText.Text = "请先选中一条";
            return;
        }

        try
        {
            var path = _service.RestoreFromTrash(item.Id);
            HasRestored = true;
            StatusText.Text = $"已恢复到 {_service.GetDisplayPath(path)}";
            Reload();
        }
        catch (Exception ex)
        {
            StatusText.Text = $"恢复失败：{ex.Message}";
        }
    }

    private void OnPurge(object sender, RoutedEventArgs e)
    {
        var item = SelectedItem;
        if (item == null)
        {
            StatusText.Text = "请先选中一条";
            return;
        }

        var result = MessageBox.Show(
            $"永久删除「{item.Name}」？此操作无法撤销。",
            "回收站", MessageBoxButton.YesNo, MessageBoxImage.Warning);
        if (result != MessageBoxResult.Yes)
            return;

        _service.PurgeTrashItem(item.Id);
        StatusText.Text = "已永久删除";
        Reload();
    }

    private void OnEmpty(object sender, RoutedEventArgs e)
    {
        if (_service.ListTrash().Count == 0)
        {
            StatusText.Text = "回收站已经是空的";
            return;
        }

        var result = MessageBox.Show(
            "清空回收站？所有已删除的笔记将无法恢复。",
            "回收站", MessageBoxButton.YesNo, MessageBoxImage.Warning);
        if (result != MessageBoxResult.Yes)
            return;

        _service.EmptyTrash();
        StatusText.Text = "回收站已清空";
        Reload();
    }

    private void OnClose(object sender, RoutedEventArgs e)
    {
        Close();
    }
}
