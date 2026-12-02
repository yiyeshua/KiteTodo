// ============================================================================
// TodoChangeNotifier.cs — 待办数据变更广播
//
// 桌面便笺、轻量笔记等页面外入口写入待办后，主窗口首页持有的是列表快照，
// 靠 TodoService 写操作统一调用 Notify() 即时刷新，避免出现
// 「便笺里转了待办、主窗口还看不到」这类不一致。
// ============================================================================

using System.Windows;

namespace KiteTodo.Helpers;

/// <summary>待办数据发生写操作时的全局通知（静态事件，无需 DI 容器）</summary>
public static class TodoChangeNotifier
{
    public static event Action? Changed;

    /// <summary>广播一次变更。若调用方不在 UI 线程，自动切换到 UI 线程再触发。</summary>
    public static void Notify()
    {
        var handler = Changed;
        if (handler == null)
            return;

        var dispatcher = Application.Current?.Dispatcher;
        if (dispatcher != null && !dispatcher.CheckAccess())
            dispatcher.BeginInvoke(handler);
        else
            handler();
    }
}
