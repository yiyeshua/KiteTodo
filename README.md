# KiteTodo - 风筝待办

一款基于 C# + WPF (.NET 8) 开发的 Windows 桌面效率工具，集成待办、记事本、专注计时、工具集合与网络电台。

---

## 目录

- [功能概览](#功能概览)
- [技术栈](#技术栈)
- [环境要求](#环境要求)
- [快速开始](#快速开始)
- [项目结构](#项目结构)
- [架构设计](#架构设计)
  - [MVVM 模式详解](#mvvm-模式详解)
  - [数据流向](#数据流向)
- [核心概念（WPF 入门必读）](#核心概念wpf-入门必读)
  - [XAML 是什么](#xaml-是什么)
  - [数据绑定 (Data Binding)](#数据绑定-data-binding)
  - [ObservableProperty 和 RelayCommand](#observableproperty-和-relaycommand)
  - [DynamicResource 主题系统](#dynamicresource-主题系统)
  - [代码后台 (Code-Behind) vs ViewModel](#代码后台-code-behind-vs-viewmodel)
- [各模块详解](#各模块详解)
  - [Models — 数据模型](#models--数据模型)
  - [Services — 服务层](#services--服务层)
  - [ViewModels — 视图模型](#viewmodels--视图模型)
  - [Views — 界面层](#views--界面层)
  - [Converters — 值转换器](#converters--值转换器)
- [数据存储](#数据存储)
- [系统托盘](#系统托盘)
- [打包发布](#打包发布)
- [常见维护操作](#常见维护操作)
  - [如何添加一个新页面](#如何添加一个新页面)
  - [如何添加新的待办字段](#如何添加新的待办字段)
  - [如何修改主题颜色](#如何修改主题颜色)
  - [如何新增一个设置项](#如何新增一个设置项)
- [依赖库说明](#依赖库说明)
- [常见问题](#常见问题)

---

## 功能概览

| 功能 | 说明 |
|------|------|
| **今日待办** | 首页，添加/编辑/删除/完成待办，支持优先级、截止日期、提醒时间；周栏快速切换日期；导出周报到剪贴板 |
| **月度总览** | 日历网格展示整月待办概览，实时显示每日完成率，点击某天查看详情 |
| **专注计时** | 番茄钟功能（25分钟专注 + 5分钟休息），支持暂停/继续/取消，自动记录完成情况 |
| **数据导出** | 将待办数据导出为 Markdown 或纯文本格式，支持自定义日期范围 |
| **记事本** | 笔记增删改查，支持转待办/事项池；手动保存时保持光标与滚动位置，离开页面或退出程序前会提示保存 |
| **轻量笔记** | 独立的纯文件记事本：磁盘上是真实 `.txt`，多级文件夹目录树 + 文档子文档 + 多标签编辑 + 2 秒防抖自动保存 |
| **桌面便签** | 一张贴在桌面的纯文本便笺（类似 Windows 便笺）：无边框置顶小窗、可拖动缩放、位置大小记忆、0.8 秒防抖自动保存为 `StickyNote\sticky.txt`。随手记没做完时点「转待办」按行加入今日待办（同名自动去重、已转行移除）；主窗口右键单条待办「显示为便笺」会把标题 + 详细内容 + 子任务清单一起贴成「☐ 标题 + 缩进内容」的一块文本，再点「转待办」时整块还原成同一条待办（内容不丢、也不会被拆成多条）。便笺内不展示、不同步待办列表 |
| **工具集合** | 内置位值计算器、二维码助手、网络电台，采用统一工作台入口和工具宿主区域 |
| **设置** | 主题切换（浅色/深色）、番茄钟时长配置、开机自启动、桌面便签开关与置顶 |
| **系统托盘** | 关闭窗口后最小化到托盘，左键显示主窗口，右键菜单支持显示主窗口、随机电台、下一随机台、显示/隐藏浮标、显示/隐藏便笺、退出 |
| **到期提醒** | 后台每 30 秒检查一次待办提醒时间，到期时弹出 Windows Toast 通知 |

---

## 技术栈

| 技术 | 版本 | 用途 |
|------|------|------|
| .NET | 8.0 | 运行时框架 |
| WPF | (内含于 .NET 8) | Windows 桌面 UI 框架 |
| WPF-UI | 3.0.5 | Fluent Design 风格控件库（现代化 UI） |
| CommunityToolkit.Mvvm | 8.3.2 | MVVM 框架，提供属性变更通知和命令绑定 |
| LibVLCSharp | 3.9.4 | 网络电台播放控制 |
| LiteDB | 5.0.21 | 嵌入式 NoSQL 本地数据库 |
| Markdig | 0.41.3 | Markdown 渲染 |
| Microsoft.Web.WebView2 | 1.0.2903.40 | 富文本/网页内容承载 |
| H.NotifyIcon | 2.4.1 | 系统托盘图标和菜单 |
| Microsoft.Toolkit.Uwp.Notifications | 7.1.3 | Windows Toast 通知 |
| QRCoder | 1.6.0 | 二维码生成 |
| VideoLAN.LibVLC.Windows | 3.0.21 | LibVLC Windows 原生运行时 |
| ZXing.Net | 0.16.10 | 二维码识别 |

---

## 环境要求

- **操作系统**：Windows 10 (1809+) 或 Windows 11
- **开发环境**：
  - [.NET 8 SDK](https://dotnet.microsoft.com/download/dotnet/8.0)
  - Visual Studio 2022 (推荐) 或 VS Code + C# 扩展
- **运行环境**（使用发布后的 exe）：
  - 自包含模式：无需额外安装，双击即可运行
  - 框架依赖模式：需安装 .NET 8 Desktop Runtime

---

## 快速开始

### 开发调试

```bash
# 克隆项目后，进入项目目录
cd KiteTodo

# 还原依赖包
dotnet restore

# 运行（调试模式）
dotnet run

# 或者构建后运行
dotnet build
```

### 打包发布

项目根目录下有一个 `publish.bat` 一键打包脚本：

```bash
# 双击运行 publish.bat，或在命令行执行：
publish.bat
```

脚本会自动：
1. 结束已运行的 KiteTodo 进程
2. 清理旧的编译产物
3. 发布为自包含单文件（含压缩，约 79MB）
4. 将产物复制到项目根目录为 `KiteTodo-Release.exe`，同时复制可选的 `libvlc-win-x64.zip`（约 44MB，仅网络电台需要）
5. 如果检测到 Inno Setup，则额外生成安装包到 `installer-output/`

---

## 项目结构

```
KiteTodo/
├── KiteTodo.csproj          # 项目配置文件（依赖包、编译选项）
├── app.ico                  # 应用程序图标
├── publish.bat              # 一键打包脚本
├── installer/               # Inno Setup 安装脚本
├── installer-output/        # 安装包输出目录
│
├── App.xaml                 # 应用级资源定义（主题、全局样式）
├── App.xaml.cs              # 应用启动逻辑（托盘、主题切换、窗口管理）
│
├── MainWindow.xaml          # 主窗口布局（导航栏 + 内容区）
├── MainWindow.xaml.cs       # 主窗口代码后台（导航事件处理）
│
├── Models/                  # 数据模型（纯数据类）
│   ├── TodoItem.cs          #   待办事项模型
│   ├── PomodoroRecord.cs    #   番茄钟记录模型
│   ├── AppSettings.cs       #   应用设置模型
│   └── Note.cs              #   笔记模型
│
├── Services/                # 服务层（数据操作、业务逻辑）
│   ├── DatabaseService.cs   #   数据库连接管理（LiteDB 单例）
│   ├── TodoService.cs       #   待办的增删改查
│   ├── NoteService.cs       #   笔记的增删改查和转待办
│   ├── ExportService.cs     #   数据导出（Markdown/纯文本）
│   └── ReminderService.cs   #   到期提醒（后台定时检查）
│
├── ViewModels/              # 视图模型（连接界面和数据）
│   ├── HomeViewModel.cs     #   首页 ViewModel
│   ├── MonthlyViewModel.cs  #   月视图 ViewModel
│   ├── PomodoroViewModel.cs #   番茄钟 ViewModel
│   ├── ExportViewModel.cs   #   导出页 ViewModel
│   ├── SettingsViewModel.cs #   设置页 ViewModel
│   └── NotebookViewModel.cs #   记事本 ViewModel
│
├── Views/Pages/             # 页面（XAML 界面 + 代码后台）
│   ├── HomePage.xaml/.cs    #   今日待办页面（含周栏导航、周报导出）
│   ├── MonthlyPage.xaml/.cs #   月度总览页面
│   ├── PomodoroPage.xaml/.cs#   番茄钟页面
│   ├── ExportPage.xaml/.cs  #   数据导出页面
│   ├── SettingsPage.xaml/.cs#   设置页面
│   ├── NotebookPage.xaml/.cs#   记事本页面
│   └── ToolCollectionPage.xaml/.cs # 工具集合工作台
│
├── Views/Tools/             # 独立工具视图
│   ├── BitValueCalculatorView.xaml/.cs # 位值计算器
│   ├── QrToolView.xaml/.cs  # 二维码助手
│   └── NoiseAndRadioToolView.xaml/.cs # 网络电台
│
└── Converters/              # 值转换器（XAML 绑定时的数据格式转换）
    └── BoolConverters.cs    #   多个 bool 相关的转换器
```

---

## 架构设计

### MVVM 模式详解

本项目使用 **MVVM (Model-View-ViewModel)** 架构模式，这是 WPF 开发的标准模式。三层各自的职责如下：

```
┌─────────────────────────────────────────────────────────────┐
│  View (视图层)                                               │
│  XAML 文件定义界面长什么样，Code-Behind 处理界面事件           │
│  例: HomePage.xaml + HomePage.xaml.cs                        │
│                                                             │
│         ↕  数据绑定 (Binding)  +  事件回调                   │
│                                                             │
│  ViewModel (视图模型层)                                      │
│  包含页面需要的数据属性和操作命令，是 View 和 Model 的桥梁    │
│  例: HomeViewModel.cs                                       │
│                                                             │
│         ↕  调用 Service 方法                                 │
│                                                             │
│  Model + Service (模型层 + 服务层)                           │
│  Model 定义数据结构，Service 负责数据的读写和业务逻辑         │
│  例: TodoItem.cs + TodoService.cs                           │
└─────────────────────────────────────────────────────────────┘
```

**为什么用 MVVM？**
- **关注点分离**：界面代码和业务逻辑分开，修改界面不影响逻辑，反之亦然
- **可测试性**：ViewModel 不依赖界面，可以单独写单元测试
- **数据绑定**：WPF 的绑定机制天然支持 MVVM，界面自动跟随数据更新

### 数据流向

以"用户添加一个待办"为例：

```
用户点击"添加"按钮
    ↓
HomePage.xaml.cs 的 OnAddTodo 事件被触发
    ↓
调用 HomeViewModel.AddTodo() 方法
    ↓
ViewModel 调用 TodoService.Insert(todoItem)
    ↓
TodoService 通过 DatabaseService 将数据写入 LiteDB
    ↓
ViewModel 更新 ObservableCollection<TodoItem>（待办列表）
    ↓
WPF 绑定机制自动通知界面刷新列表显示
```

---

## 核心概念（WPF 入门必读）

### XAML 是什么

XAML (Extensible Application Markup Language) 是 WPF 用来描述界面的标记语言，类似 HTML。

```xml
<!-- 一个简单的按钮 -->
<Button Content="点击我" Click="OnButtonClick" />

<!-- 一个文本绑定到 ViewModel 的 Title 属性 -->
<TextBlock Text="{Binding Title}" />
```

每个 `.xaml` 文件都有一个对应的 `.xaml.cs` 文件（称为"代码后台"），用来处理事件逻辑。

### 数据绑定 (Data Binding)

数据绑定是 WPF 最核心的机制，它让界面元素自动跟随数据变化。

```xml
<!-- XAML 中 -->
<TextBlock Text="{Binding UserName}" />
```

```csharp
// ViewModel 中
[ObservableProperty]
private string _userName = "张三";

// 当代码中修改 UserName = "李四" 时，界面上的文本会自动变成"李四"
```

**绑定方向**：
- `{Binding Name}` — 单向绑定（数据 → 界面）
- `{Binding Name, Mode=TwoWay}` — 双向绑定（数据 ↔ 界面，常用于输入框）

**DataContext**：
每个页面在构造函数中设置 `DataContext = _vm`，这告诉 WPF "这个页面中所有的 `{Binding}` 都去 `_vm` 这个对象上找属性"。

### ObservableProperty 和 RelayCommand

这是 `CommunityToolkit.Mvvm` 库提供的两个关键特性，大幅减少 MVVM 样板代码。

**[ObservableProperty]**：自动生成带通知的属性

```csharp
// 你只需要写这一行：
[ObservableProperty]
private string _title = "";

// 编译器会自动生成：
// public string Title
// {
//     get => _title;
//     set => SetProperty(ref _title, value);  // 自动触发 UI 更新
// }
```

注意：字段名用 `_camelCase`（下划线+小驼峰），自动生成的属性名是 `PascalCase`（大驼峰）。

**[RelayCommand]**：自动生成可绑定的命令

```csharp
// 你只需要写方法：
[RelayCommand]
private void Save()
{
    // 保存逻辑
}

// 编译器自动生成：
// public IRelayCommand SaveCommand { get; }
// 在 XAML 中可以这样绑定：<Button Command="{Binding SaveCommand}" />
```

### DynamicResource 主题系统

项目使用 `DynamicResource` 实现主题切换（浅色/深色）。

在 `App.xaml` 中定义了 12 个自定义颜色资源：

```xml
<SolidColorBrush x:Key="CustomWindowBg" Color="#F3F3F3"/>    <!-- 窗口背景色 -->
<SolidColorBrush x:Key="CustomCardBg" Color="#F0F4F8"/>      <!-- 卡片背景色 -->
<SolidColorBrush x:Key="CustomFg" Color="#222222"/>           <!-- 主文字颜色 -->
<!-- ... 共 12 个 -->
```

在 XAML 中使用：
```xml
<Border Background="{DynamicResource CustomCardBg}">
```

切换主题时，`App.xaml.cs` 中的 `ApplyTheme()` 方法会替换这些资源的颜色值，界面会自动刷新。

**DynamicResource vs StaticResource**：
- `StaticResource`：加载时解析一次，之后不变
- `DynamicResource`：运行时可动态替换，主题切换必须用这个

### 代码后台 (Code-Behind) vs ViewModel

本项目中，每个页面有两个 C# 文件：

| 文件 | 职责 | 示例 |
|------|------|------|
| `xxxPage.xaml.cs` (Code-Behind) | 处理 XAML 事件回调，做"事件→ViewModel"的桥接 | `OnAddTodo` → `_vm.AddTodo()` |
| `xxxViewModel.cs` (ViewModel) | 包含业务数据和逻辑，不知道界面长什么样 | 管理待办列表、调用数据库 |

**原则**：Code-Behind 越薄越好，尽量把逻辑放在 ViewModel 中。

---

## 各模块详解

### Models -- 数据模型

纯数据类，定义了应用中使用的数据结构。每个类对应数据库中的一个集合（类似数据库中的表）。

| 文件 | 说明 | 关键字段 |
|------|------|----------|
| `TodoItem.cs` | 待办事项 | Id, Title, Description, ScheduledDate, Priority, Progress, IsCompleted, ReminderTime, PomodoroCount, CreatedAt |
| `PomodoroRecord.cs` | 番茄钟记录 | Id, StartTime, DurationMinutes, IsCompleted |
| `AppSettings.cs` | 应用设置 | Id, ThemeMode, PomodoroDuration, ShortBreakDuration, LongBreakDuration, LongBreakInterval, LaunchAtStartup |
| `Note.cs` | 笔记 | Id, Title, Content, CreatedAt, UpdatedAt |

### Services -- 服务层

负责数据操作和业务逻辑，被 ViewModel 调用。

| 文件 | 说明 |
|------|------|
| `DatabaseService.cs` | LiteDB 数据库连接管理。使用**单例模式**，全局只有一个数据库连接实例。数据库文件路径：`%LOCALAPPDATA%\KiteTodo\kitetodo.db` |
| `TodoService.cs` | 待办事项的 CRUD 操作（增删改查）、按日期范围查询、月统计。所有读写最终需要 DatabaseService 操作 LiteDB |
| `NoteService.cs` | 笔记的 CRUD 操作，支持“转待办”功能 |
| `ExportService.cs` | 数据导出功能，支持 Markdown 和纯文本两种格式 |
| `ReminderService.cs` | 到期提醒服务。启动一个后台定时器（每 30 秒检查一次），发现到期待办时弹出 Windows Toast 通知 |

### ViewModels -- 视图模型

每个页面对应一个 ViewModel，包含页面所需的数据和操作。

| 文件 | 对应页面 | 核心功能 |
|------|----------|----------|
| `HomeViewModel.cs` | 今日待办 | 管理待办列表、添加/编辑/删除/完成、按日切换、周栋导航、生成周报 |
| `MonthlyViewModel.cs` | 月度总览 | 生成日历网格(7x6)、按天聚合待办、选中日期查看详情 |
| `PomodoroViewModel.cs` | 专注计时 | 计时状态机（空闲→专注→休息）、暂停/继续/取消、记录统计 |
| `ExportViewModel.cs` | 数据导出 | 生成预览、保存到文件 |
| `SettingsViewModel.cs` | 设置 | 加载/保存设置、主题即时切换、注册表管理 |
| `NotebookViewModel.cs` | 记事本 | 管理笔记列表、保存/删除/转待办/转事项池 |

### Views -- 界面层

每个页面由一对文件组成：`.xaml`（界面布局）+ `.xaml.cs`（事件处理代码后台）。

| 页面 | 功能要点 |
|------|----------|
| `HomePage` | 最轭杂的页面。包含待办列表、新增/编辑表单、优先级选择、周栋导航、右键移动、周报导出 |
| `MonthlyPage` | 日历网格 + 弹出式详情浮层。网格显示每天的完成率进度条。使用事件冤泡控制浮层开关 |
| `PomodoroPage` | 圆形计时器显示 + 4 个动态显示/隐藏的操作按断 |
| `ExportPage` | 格式选择 + 预览区 + 导出③按童 |
| `SettingsPage` | 各设置项通过双向绑定到 ViewModel 属性 |
| `NotebookPage` | 左侧笔记列表 + 右侧编辑区。支持拖动分隔符改变宽度，离开页面或退出程序前对未保存内容进行确认 |
| `ToolCollectionPage` | 工具工作台入口，按需装载位值计算器、二维码助手和网络电台 |

### Converters -- 值转换器

`IValueConverter` 是 WPF 绑定系统中的数据格式转换工具。当绑定的数据类型与界面控件期望的类型不同时使用。

`BoolConverters.cs` 中包含以下转换器：

| 转换器 | 功能 | 使用场景 |
|--------|------|----------|
| `BoolToVisibility` | bool → Visible/Collapsed | 控制元素的显示/隐藏 |
| `InverseBoolToVisibility` | bool → Collapsed/Visible | 反向控制显示/隐藏 |
| `BoolToStrikethrough` | bool → Strikethrough/None | 已完成的待办显示删除线 |
| `BoolToOpacity` | bool → 0.5/1.0 | 已完成的待办变半透明 |
| `PriorityToBrush` | 优先级数字 → 颜色画刷 | 不同优先级显示不同颜色 |

### 轻量笔记（纯文件版，与上面的内嵌"记事本"相互独立）

左侧主导航的「轻量笔记」入口，使用一个完全独立于 LiteDB 的纯文件存储方案：

- **存储位置**：`%LOCALAPPDATA%\KiteTodo\QuickNotes`，每个笔记就是磁盘上一个真实的 `.txt` 文件，任意编辑器都能打开。
- **目录结构**：普通文件夹可多级嵌套；某篇笔记的子文档放在同名的 `笔记名.txt.children\` 目录中，界面上显示为笔记节点的子节点。
- **操作方式**：顶部工具栏新建笔记/文件夹/子文档/重命名/删除；目录树右键菜单功能相同；双击笔记打开到标签页。
- **保存策略**：输入停止 2 秒后自动写盘；切换标签、切换页面、关闭标签、程序退出前都会立即保存；`Ctrl+S` 可手动触发。保存失败时保留未保存状态并自动重试。
- **备份与恢复**：轻量笔记已纳入「数据导出」页面的 JSON 备份：备份文件中以相对路径 + 文本内容的形式保存全部 `.txt`。恢复时采用**合并**策略，不删除本机已有笔记；同名但内容不同的文件会另存为「(恢复冲突 时间).txt」供人工取舍。旧版本备份没有该字段时自动跳过。
- **全局搜索**：「搜索」页面可同时搜到轻量笔记，结果按「轻量笔记」分组显示；点击结果会跳转到轻量笔记页、打开对应文件并选中关键词。
- **与主程序打通**：工具栏和右键菜单提供「转待办」（排期今天）、「转事项池」、「提取清单待办」（把未勾选的 `- [ ]` 行批量生成今日待办）。标题优先取首个 `# 一级标题`，否则用文件名；全文作为描述，分类统一标记为 `轻量笔记`。转换**只读取、不修改原 txt**，原文默认保留；入口会先 flush 未落盘的改动，避免转到旧内容。
- **回收站**：删除改为移入 `%LOCALAPPDATA%\KiteTodo\QuickNotesTrash`（在笔记根目录之外，不会被目录树/搜索/备份扫描到），工具栏「回收站」可恢复、永久删除或清空；恢复时若原位被占用会自动追加 `(2)` 编号。
- **外部修改保护**：保存前若发现磁盘内容与我们上次写入的不同（说明被其他编辑器改过），会先把磁盘版本另存为 `笔记名(外部修改 时间).txt`，再写回当前内容，不静默覆盖。
- **稳健性**：工具栏与右键菜单的删除都会先弹确认框；名称会自动过滤非法字符、Windows 保留设备名（`CON`/`NUL`/`COM1` 等）、结尾的点与空格，并避开 `.children` 这个子文档容器专用后缀（否则文件夹会从目录树里消失）；文档名误输 `.txt` 也不会变成 `名称.txt.txt`。新建/重命名/删除遇到文件占用等异常时，会在状态栏提示原因而不是崩溃。
- **主要代码**：`Services/QuickNoteService.cs`、`Services/QuickNoteConvertService.cs`、`ViewModels/QuickNoteViewModel.cs`、`Views/Pages/QuickNotePage.xaml(.cs)`、`Views/QuickNoteTrashDialog.xaml(.cs)`。

> 轻量笔记的数据不经过 LiteDB；若要整体搬迁，既可以用「数据导出」页面的 JSON 备份，也可以直接复制 `QuickNotes` 文件夹。

---

## 数据存储

本项目使用 **LiteDB** 嵌入式数据库，无需安装任何数据库服务。

- **数据库文件位置**：`%LOCALAPPDATA%\KiteTodo\kitetodo.db`
  - 即 `C:\Users\<用户名>\AppData\Local\KiteTodo\kitetodo.db`
- **数据库类型**：NoSQL 文档数据库（类似 MongoDB，但嵌入在应用中）
- **连接模式**：`Connection=shared`（允许多线程并发读写）
- **数据集合**（类似 SQL 中的表）：
  - `TodoItem` — 待办事项
  - `PomodoroRecord` — 番茄钟记录
  - `AppSettings` — 应用设置

**备份数据**：有两种方式——

1. 在「数据导出」页面点击「备份到文件」，导出包含 LiteDB 全部集合 **以及轻量笔记 `.txt` 内容** 的 JSON 文件；恢复时轻量笔记采用合并策略，不会覆盖本机文件。程序自动生成的「(外部修改 …)」「(恢复冲突 …)」副本不会重复写进备份或搜索结果（目录树里仍能看到，便于手动清理）。
2. 直接复制 `%LOCALAPPDATA%\KiteTodo\kitetodo.db` 和 `%LOCALAPPDATA%\KiteTodo\QuickNotes` 文件夹（两个都要复制，否则会漏掉轻量笔记）。

**重置数据**：删除 `kitetodo.db` 文件，应用会自动重建空数据库。

---

## 系统托盘

应用使用 `H.NotifyIcon` 库实现系统托盘功能，在 `App.xaml.cs` 中配置。

**行为**：
- 关闭主窗口 → 隐藏到系统托盘（不退出应用）
- 左键点击托盘图标 → 显示主窗口
- 右键点击托盘图标 → 弹出菜单（"显示主窗口" / "随机电台" / "下一随机台" / "显示/隐藏浮标" / "退出"）

**技术细节**：
- 使用 `Dispatcher.BeginInvoke()` 而非 `Dispatcher.Invoke()` 来处理托盘事件回调
- 原因：Win32 弹出菜单在回调时仍持有焦点，同步调用会导致窗口无法激活
- 使用 `Topmost = true → false` 技巧强制将窗口提到前台

---

## 打包发布

### 使用脚本（推荐）

```bash
# 双击 publish.bat 或命令行运行
publish.bat
```

脚本会生成单文件发布产物 `KiteTodo-Release.exe`，以及 exe 同目录的可选文件 `libvlc-win-x64.zip`（VLC 原生运行库，只供网络电台使用）。若系统已安装 Inno Setup，还会继续编译安装包到 `installer-output/`。分发时若不需要网络电台，可以只带 exe。

### 手动打包

```bash
dotnet publish KiteTodo.csproj -c Release -r win-x64 --self-contained true ^
    -p:PublishSingleFile=true ^
    -p:IncludeNativeLibrariesForSelfExtract=true ^
    -p:EnableCompressionInSingleFile=true ^
    -p:DebugType=none ^
    -p:DebugSymbols=false
```

**参数说明**：

| 参数 | 说明 |
|------|------|
| `-c Release` | 使用 Release 配置编译 |
| `-r win-x64` | 目标平台为 Windows 64 位 |
| `--self-contained true` | 自包含模式，打包 .NET 运行时 |
| `PublishSingleFile` | 打包为单个 exe 文件 |
| `EnableCompressionInSingleFile` | 压缩单文件（当前约 79MB；不压缩会明显增大） |
| `DebugType=none` | 不生成调试符号文件（.pdb） |

**注意**：WPF 项目不支持 `PublishTrimmed=true`（IL 裁剪），会报错 NETSDK1168。

**补充说明**：
- 网络电台使用 LibVLC 播放。VLC 原生运行时**不再嵌入 exe**，而是作为可选文件 `libvlc-win-x64.zip` 放在 exe 同目录；首次使用网络电台时自动解压到 `%LOCALAPPDATA%\KiteTodo\RuntimeCache\libvlc\win-x64\vlc-1.0.0.0`。不使用网络电台时可直接删掉该 zip，其它功能不受影响。
- 如果本机安装了 Inno Setup 6，`publish.bat` 会自动调用 `installer/KiteTodo.iss` 生成安装程序

---

## 常见维护操作

### 如何添加一个新页面

以添加一个"统计"页面为例：

**第 1 步：创建 ViewModel**

在 `ViewModels/` 目录新建 `StatisticsViewModel.cs`：

```csharp
using CommunityToolkit.Mvvm.ComponentModel;

namespace KiteTodo.ViewModels;

public partial class StatisticsViewModel : ObservableObject
{
    // [ObservableProperty] 声明数据属性
    [ObservableProperty]
    private string _summary = "";

    // [RelayCommand] 声明命令
    [RelayCommand]
    private void LoadData()
    {
        // 加载统计数据的逻辑
    }
}
```

**第 2 步：创建 Page**

在 `Views/Pages/` 目录新建 `StatisticsPage.xaml`：

```xml
<Page x:Class="KiteTodo.Views.Pages.StatisticsPage"
      xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation"
      xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml"
      xmlns:ui="http://schemas.lepo.co/wpfui/2022/xaml">

    <Grid Margin="24">
        <TextBlock Text="{Binding Summary}" FontSize="16" />
    </Grid>
</Page>
```

新建 `StatisticsPage.xaml.cs`：

```csharp
using System.Windows.Controls;
using KiteTodo.ViewModels;

namespace KiteTodo.Views.Pages;

public partial class StatisticsPage : Page
{
    private readonly StatisticsViewModel _vm = new();

    public StatisticsPage()
    {
        InitializeComponent();
        DataContext = _vm;
    }
}
```

**第 3 步：注册到导航栏**

在 `MainWindow.xaml` 的 `NavigationView.MenuItems` 中添加：

```xml
<ui:NavigationViewItem Content="统计" TargetPageType="{x:Type pages:StatisticsPage}">
    <ui:NavigationViewItem.Icon>
        <ui:SymbolIcon Symbol="DataBarVertical24"/>
    </ui:NavigationViewItem.Icon>
</ui:NavigationViewItem>
```

### 如何添加新的待办字段

以添加"标签 (Tag)"字段为例：

1. **修改 Model**：在 `Models/TodoItem.cs` 中添加属性
   ```csharp
   public string Tag { get; set; } = "";
   ```

2. **修改 ViewModel**：在 `HomeViewModel.cs` 中添加对应的可编辑属性
   ```csharp
   [ObservableProperty]
   private string _editTag = "";
   ```

3. **修改 View**：在 `HomePage.xaml` 的编辑表单区域添加输入控件
   ```xml
   <TextBox Text="{Binding EditTag, Mode=TwoWay}" />
   ```

4. **无需修改数据库**：LiteDB 是 NoSQL 数据库，自动处理新字段，无需迁移

### 如何修改主题颜色

1. 打开 `App.xaml`，修改 `<SolidColorBrush x:Key="CustomXxx">` 的颜色值（这是浅色主题的默认值）
2. 打开 `App.xaml.cs`，找到 `ApplyTheme()` 方法，修改深色主题对应的颜色值
3. 所有使用 `{DynamicResource CustomXxx}` 的界面元素都会自动更新

### 如何新增一个设置项

以添加"自动保存间隔"为例：

1. **添加数据字段**：在 `Models/AppSettings.cs` 中添加
   ```csharp
   public int AutoSaveInterval { get; set; } = 5;  // 默认 5 分钟
   ```

2. **添加 ViewModel 属性**：在 `ViewModels/SettingsViewModel.cs` 中添加
   ```csharp
   [ObservableProperty]
   private int _autoSaveInterval = 5;
   ```
   并在 `LoadSettings()` 和 `SaveSettings()` 方法中添加对应的读写逻辑

3. **添加界面控件**：在 `Views/Pages/SettingsPage.xaml` 中添加
   ```xml
   <ui:CardControl Header="自动保存间隔（分钟）">
       <ui:NumberBox Value="{Binding AutoSaveInterval, Mode=TwoWay}" Minimum="1" Maximum="60" />
   </ui:CardControl>
   ```

---

## 依赖库说明

### WPF-UI (3.0.5)

提供 Windows 11 Fluent Design 风格的 WPF 控件。本项目使用的主要控件：

| 控件 | 用途 |
|------|------|
| `FluentWindow` | 主窗口（带 Mica 材质效果） |
| `NavigationView` | 左侧导航栏 |
| `TitleBar` | 自定义标题栏 |
| `CardControl` | 卡片式容器 |
| `SymbolIcon` | Fluent 图标 |
| `NumberBox` | 数字输入框 |

### CommunityToolkit.Mvvm (8.3.2)

微软官方的 MVVM 工具库，提供：
- `ObservableObject` — ViewModel 基类
- `[ObservableProperty]` — 自动生成带通知的属性
- `[RelayCommand]` — 自动生成命令
- `ObservableCollection<T>` — 带通知的集合（增删元素时自动刷新界面）

### LiteDB (5.0.21)

嵌入式 NoSQL 文档数据库，特点：
- 无需安装数据库服务，零配置
- 数据存储为 BSON 格式（类似 JSON）
- 支持 LINQ 查询
- 单文件存储，便于备份和迁移

### H.NotifyIcon (2.4.1)

系统托盘图标库，支持：
- 托盘图标显示
- 左键/右键菜单
- 气泡通知

### Microsoft.Toolkit.Uwp.Notifications (7.1.3)

Windows Toast 通知库，用于发送系统级通知（待办到期提醒）。

### LibVLCSharp (3.9.4) + VideoLAN.LibVLC.Windows (3.0.21)

网络电台播放组件，提供：
- 流媒体音频播放
- 随机电台与下一随机台切换
- 发布时所需的 VLC 原生运行时

### QRCoder (1.6.0) + ZXing.Net (0.16.10)

二维码工具组件，提供：
- 文本二维码生成
- 中心 Logo 叠加导出
- 从图片解析二维码内容

---

## 常见问题

**Q: 数据存在哪里？换电脑怎么办？**

A: 数据存储在 `%LOCALAPPDATA%\KiteTodo\kitetodo.db`。换电脑时，复制这个文件到新电脑的相同路径即可。

**Q: 程序关闭后数据会丢失吗？**

A: 不会。待办、设置等数据会正常持久化到 LiteDB；记事本如果存在未保存编辑，离开记事本页面或通过托盘退出程序前会弹出保存确认。

**Q: 发布后网络电台为什么也能直接播放？**

A: exe 同目录带有可选的 `libvlc-win-x64.zip`（约 44MB）。程序首次使用网络电台时会把它解压到 `%LOCALAPPDATA%\KiteTodo\RuntimeCache\libvlc\win-x64\vlc-1.0.0.0`，之后直接调用本地运行时播放流媒体。如果只拷贝 exe 而不带这个 zip，网络电台会提示找不到运行库，其它功能不受影响。

**Q: `publish.bat` 除了生成 exe，还会生成什么？**

A: 除了 `KiteTodo-Release.exe`，还会在根目录生成 `libvlc-win-x64.zip`（网络电台运行库，可选）。如果机器上能找到 Inno Setup 6 编译器，脚本还会继续生成安装包，输出到 `installer-output/`；如果找不到，就只保留单文件发布结果和外置运行库包。

**Q: 为什么打包后的 exe 有 79MB 这么大？**

A: 因为使用了自包含模式，exe 中包含完整的 .NET 8 + WPF 运行时（约 60MB），且 WPF 项目不支持 `PublishTrimmed`（IL 裁剪）。VLC 运行库已经拆到 exe 旁边可选 zip 里，不再占用 exe 体积——此前把它嵌进主 DLL 时 exe 高达 129MB。如果目标电脑已安装 .NET 8 Desktop Runtime，可改用框架依赖模式打包（约 10-20MB）。

**Q: 编译时报错 `CSC : error CS2012` 文件被占用**

A: KiteTodo.exe 正在运行中。先关闭程序（或通过任务管理器结束 KiteTodo.exe 进程），再重新编译。

**Q: 打开项目后 XAML 设计器报错**

A: 这是 WPF-UI 自定义控件导致的设计器兼容性问题。不影响编译和运行。直接 `dotnet run` 即可正常运行。

**Q: 如何查看项目中使用了哪些图标？**

A: WPF-UI 使用 Fluent System Icons，在代码中搜索 `Symbol=` 可以找到所有使用的图标名称。图标列表可参考 [Fluent UI System Icons](https://github.com/microsoft/fluentui-system-icons)。
