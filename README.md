# KiteTodo - 风筝待办

一款基于 .NET 8 + WPF 的 Windows 桌面效率工具，集待办管理、笔记编辑、专注计时、流程图设计、实用工具于一体。

---

## 功能概览

| 功能 | 说明 |
|------|------|
| **今日待办** | 首页，添加/编辑/删除/完成待办，支持优先级、进度、标签分类、子任务、周期重复、周栏快速切换日期、一键生成周报 |
| **月度总览** | 日历网格展示整月待办概览，实时显示每日完成率，点击某天查看详情 |
| **事项池** | 待排期事项缓冲区，支持待处理/等待他人/已排期三种状态，可与待办双向转换 |
| **专注计时** | 番茄钟（25分钟专注+5分钟休息），支持暂停/继续/取消、绑定待办、心情打卡、历史记录 |
| **全局搜索** | 跨待办、事项池、笔记（轻量笔记）、笔记本 Pro 搜索，点击结果跳转到对应页面并定位 |
| **流程设计** | 流程图绘制工具，支持节点拖拽、连线、导出图片，保存到数据库或文件 |
| **工具集合** | 位值计算器、二维码助手、网络电台、文件摘要校验、导航大全、环境音、手绘白板 |
| **笔记本** | 基于 AINote 集成，CodeMirror 6 编辑器，Markdown/纯文本双模式，文件树管理，多标签页，模板系统，AI 辅助写作（数据目录 `notes\`） |
| **轻量笔记** | 统一的纯 `.txt` 文件笔记：多级文件夹目录树 + 文档子文档 + 多标签编辑 + 2 秒防抖自动保存；行号栏、当前行高亮、A-/A+ 字号、自动换行开关；转待办/事项池、清单批量提取、回收站、外部修改保护（数据目录 `QuickNotes\`）。早期 LiteDB 旧记事本的数据在启动时自动迁移到这里 |
| **桌面便签** | 类似 Windows 便笺的纯文本小窗：无边框置顶、可拖动缩放、位置大小记忆、自动保存；随手记按行「转待办」，主窗口右键单条待办「显示为便笺」会把标题、详细内容、子任务一起贴进来 |
| **MD阅读** | WebView2 Markdown 阅读器 |
| **数据导出** | 待办导出 Markdown/纯文本，JSON 完整备份（含轻量笔记与便笺文本）、笔记本 Pro 目录备份/恢复、旧笔记一键迁移 |
| **设置** | 主题切换（浅色/深色）、番茄钟时长、自定义标签、AI 配置、桌面便签开关与置顶 |
| **系统托盘** | 关闭窗口最小化到托盘，左键恢复，右键菜单（显示主窗口/随机电台/浮标/显示隐藏桌面便签/退出） |
| **到期提醒** | 后台每 30 秒检查待办提醒，右下角弹出通知 |

---

## 技术栈

| 技术 | 用途 |
|------|------|
| .NET 8 + WPF | 桌面框架 |
| WPF-UI 3.0.5 | Fluent Design 控件库 |
| CommunityToolkit.Mvvm 8.3.2 | MVVM 框架 |
| LiteDB 5.0.21 | 嵌入式 NoSQL 数据库 |
| WebView2 | 笔记本前端承载（AINote React 应用） |
| CodeMirror 6 (via AINote) | Markdown/纯文本编辑器 |
| LibVLCSharp 3.9.4 | 网络电台播放 |
| Markdig 0.41.3 | Markdown 渲染 |
| QRCoder + ZXing.Net | 二维码生成与解析 |
| H.NotifyIcon 2.4.1 | 系统托盘 |

---

## 快速开始

```bash
# 开发运行
dotnet run

# 打包发布（输出 KiteTodo-Release.exe 到根目录）
dotnet publish -c Release -r win-x64 --self-contained true \
    -p:PublishSingleFile=true \
    -p:IncludeNativeLibrariesForSelfExtract=true \
    -p:EnableCompressionInSingleFile=true \
    -p:DebugType=none -p:DebugSymbols=false
```

**环境要求**：Windows 10 (1809+) 或 Windows 11，[.NET 8 SDK](https://dotnet.microsoft.com/download/dotnet/8.0)

---

## 项目结构

```
KiteTodo/
├── App.xaml / App.xaml.cs           # 应用入口、主题切换、托盘、浮标
├── MainWindow.xaml / .cs            # 主窗口（导航栏 + 内容区）
├── KiteTodo.csproj                  # 项目配置
├── Resources/NoteApp/               # AINote 前端静态资源 + webview-bridge.js
│
├── Models/                          # 数据模型
│   ├── TodoItem.cs                  # 待办（含子任务、周期重复）
│   ├── BacklogItem.cs               # 事项池
│   ├── Note.cs                      # 旧版笔记（LiteDB）
│   ├── PomodoroRecord.cs            # 番茄钟记录
│   ├── FlowchartStorageItem.cs      # 流程设计
│   └── AppSettings.cs               # 全局设置
│
├── Services/                        # 业务逻辑 + 数据访问
│   ├── DatabaseService.cs           # LiteDB 单例
│   ├── TodoService.cs               # 待办 CRUD
│   ├── BacklogService.cs            # 事项池 CRUD
│   ├── NoteService.cs               # 旧笔记 CRUD
│   ├── NoteAppBridgeService.cs      # 🆕 AINote IPC 桥接（替代 Tauri 后端）
│   ├── BackupService.cs             # 🆕 数据备份/恢复/迁移
│   ├── ExportService.cs             # 待办导出
│   ├── SearchService.cs             # 全局搜索
│   ├── ReminderService.cs           # 到期提醒
│   └── AlertService.cs              # 桌面通知
│
├── ViewModels/                      # MVVM 视图模型
│   ├── HomeViewModel.cs             # 今日待办
│   ├── MonthlyViewModel.cs          # 月度总览
│   ├── BacklogViewModel.cs          # 事项池
│   ├── PomodoroViewModel.cs         # 番茄钟（静态单例）
│   ├── ExportViewModel.cs           # 数据导出
│   ├── SettingsViewModel.cs         # 设置
│   ├── QuickNoteViewModel.cs        # 轻量笔记（统一笔记）
│   └── NotebookProViewModel.cs      # 🆕 笔记本 Pro
│
├── Views/Pages/                     # 导航页面
│   ├── HomePage, MonthlyPage, BacklogPage
│   ├── PomodoroPage, SearchPage
│   ├── DiagramDesignerPage          # 流程设计
│   ├── ToolCollectionPage           # 工具集合工作台
│   ├── NotebookProPage              # 🆕 笔记本（WebView2 + AINote）
│   ├── ExportPage, SettingsPage
│
├── Views/Tools/                     # 内嵌工具
│   ├── BitValueCalculatorView       # 位值计算器
│   ├── QrToolView                   # 二维码助手
│   ├── NoiseAndRadioToolView        # 网络电台
│   ├── FileHashToolView             # 文件摘要校验
│   ├── NavigationDirectoryToolView  # 导航大全
│   ├── AmbientSoundToolView         # 环境音
│   └── ExcalidrawToolView           # 手绘白板
│
├── Views/                           # 浮标 + 对话框
│   ├── FloatingEntryWindow          # 桌面浮标（番茄钟状态）
│   ├── BacklogTransferDialog        # 事项转换对话框
│   └── FocusCompleteDialog          # 专注完成对话框
│
├── Converters/                      # IValueConverter
├── Helpers/                         # 跨页面通信静态类
└── Controls/                        # 自定义控件
```

---

## 架构设计

### 笔记本 Pro 架构（AINote 集成）

```
┌──────────────────────────────────────────────────────┐
│  WPF 主窗口 (MainWindow)                              │
│  └── NavigationView → NotebookProPage                │
│      └── WebView2 控件                                │
│          └── AINote React 前端                         │
│              ├── CodeMirror 6 编辑器                   │
│              ├── 文件树 / 标签页 / Markdown 预览        │
│              ├── 模板选择器 / AI 面板                   │
│              └── 设置（含 AI 配置）                     │
│                  │                                    │
│                  │ invoke() → webview-bridge.js       │
│                  │     ↓ window.chrome.webview         │
│                  │     ↓ postMessage                  │
│                  ▼                                    │
│          NoteAppBridgeService (.NET)                  │
│          ├── 文件 CRUD（替代 Tauri Rust 后端）         │
│          ├── 目录扫描 / 搜索 / 标签                    │
│          ├── AI API 调用（OpenAI 兼容 / Ollama）       │
│          └── 对话框 / 导入导出 / 备份                  │
│              │                                        │
│              ▼                                        │
│          文件系统 (%LOCALAPPDATA%\KiteTodo\notes\)     │
└──────────────────────────────────────────────────────┘
```

### 传统 MVVM 架构（待办/设置等）

```
View (XAML) ←→ ViewModel ([ObservableProperty]) ←→ Service → DatabaseService (LiteDB)
```

---

## 数据存储

| 数据类型 | 存储方式 | 路径 |
|---------|---------|------|
| 待办/事项池/番茄钟/流程图/设置 | LiteDB | `%LOCALAPPDATA%\KiteTodo\kitetodo.db` |
| 旧记事本遗留数据（仅供迁移/回滚，界面不再展示） | LiteDB `notes` 集合 | `%LOCALAPPDATA%\KiteTodo\kitetodo.db` |
| 笔记本 Pro（.md/.txt 文件） | 文件系统 | `%LOCALAPPDATA%\KiteTodo\notes\` |
| 笔记本标签/配置/最近访问 | JSON 文件 | `notes\.kite-tags.json` 等 |
| AINote 前端缓存 | ZIP 解压 | `%LOCALAPPDATA%\KiteTodo\NoteAppCache\` |
| 轻量笔记（.txt 文件树） | 文件系统 | `%LOCALAPPDATA%\KiteTodo\QuickNotes\` |
| 轻量笔记回收站 | 文件系统 | `%LOCALAPPDATA%\KiteTodo\QuickNotesTrash\` |
| 桌面便签随手记 | 单个 txt | `%LOCALAPPDATA%\KiteTodo\StickyNote\sticky.txt` |
| LibVLC 运行时 | ZIP 解压 | `%LOCALAPPDATA%\KiteTodo\RuntimeCache\libvlc\` |

> 两套笔记（笔记本 Pro / 轻量笔记）数据目录互相独立，不会互相覆盖。旧「记事本」已合并进轻量笔记：首次启动时把 LiteDB `notes` 集合一次性迁成 `QuickNotes\` 下的 `.txt`（标题写进正文首行、父子层级映射为子文档、不覆盖已有文件），原 LiteDB 数据保留以便回滚，旧备份恢复时也会自动转换。

---

## 关键注意事项

1. **WPF-UI NavigationView** 切换页面会销毁旧实例。需要跨页面保持状态的组件必须用静态单例（如 `PomodoroViewModel.Instance`）
2. **LibVLC** 首次使用前需先解压运行时到本地缓存目录
3. **AINote 前端更新**：在 AINote 目录 `npm run build` → 复制 `dist/*` 到 `Resources/NoteApp/` → 修改 `index.html` 为相对路径并添加 `webview-bridge.js` 引用 → 重新发布
4. **单文件发布**：AINote 前端资源以嵌入 ZIP 打进 exe，运行时解压到 `NoteAppCache`；`IncludeNativeLibrariesForSelfExtract` 必须开启
5. **数据备份**：导出页面提供完整备份（JSON）+ 笔记本目录备份；轻量笔记与桌面便签文本随 JSON 备份一起导出，恢复时采用合并策略、不覆盖本机已有内容；旧备份中的 `Notes` 字段会在恢复时自动转成轻量笔记
6. **全内嵌单文件**：.NET 8 运行时、AINote 前端、libvlc 电台运行库全部打进一个 exe（约 123MB），**转发时只需要这一个文件**，不需要附 zip 或安装包；首次打开网络电台时会从嵌入资源解压到 `RuntimeCache`，首次会慢几秒。唯一的外部依赖是系统自带的 **WebView2 Runtime**（笔记本 Pro / MD阅读 / 环境音 / 手绘白板需要，Win10/11 通常随 Edge 预装，精简系统需另装 Evergreen Runtime）
7. **两条线合并 + 笔记收敛**：本版本包含 GitHub dev 的「笔记本 Pro（AINote）」与本地分支的「轻量笔记 / 桌面便签 / 打包瘦身」；旧 LiteDB「记事本」已合并进轻量笔记（含行号/字号/换行编辑器能力），导航只保留轻量笔记与 MD阅读

---

## 常见维护

### 更新 AINote 集成
```bash
cd E:\tools\AINote\notes-app
npm run build
# 复制 dist/* 到 E:\tools\KiteTodo\Resources\NoteApp\
# 修改 index.html：路径改为 ./assets/xxx，添加 <script src="./webview-bridge.js">
# 重新发布 KiteTodo
```

### 发布单文件
```bash
cd E:\tools\KiteTodo
dotnet publish -c Release -r win-x64 --self-contained true \
  -p:PublishSingleFile=true \
  -p:IncludeNativeLibrariesForSelfExtract=true \
  -p:EnableCompressionInSingleFile=true \
  -p:DebugType=none -p:DebugSymbols=false
# 产物：bin\Release\net8.0-windows10.0.17763.0\win-x64\publish\KiteTodo.exe
# 只需分发 publish 目录下的 KiteTodo.exe：单文件已内嵌全部运行库。
# 也可直接运行根目录的 build-singlefile.bat（会自动把 exe 复制到根目录）。
```
