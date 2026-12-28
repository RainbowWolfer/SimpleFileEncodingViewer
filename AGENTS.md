# SimpleFileEncodingViewer — 项目开发约定（Gemini / Antigravity）

> **当前阶段：** 本地开发
> 合法值（仅改上一行）：`本地开发` | `交付` | `后续维护`。`本地开发` 允许大胆重构与清理无用代码；`交付` / `后续维护` 默认稳态修 bug，除非用户明确要求大改。

本文件为 `SimpleFileEncodingViewer` 最高优先级编码与架构速查。需要规则自检时，按需调用 `.agents/skills/review-rules/SKILL.md` 及本机全局 Skill。

---

## 1. 技术栈与目录结构

- **定位**：轻量原生只读 Windows WPF 桌面查看工具（Viewer），用于递归并行扫描目录内文本文件的字符编码（ASCII / UTF-8 / UTF-16 / UTF-32 / GBK / GB2312 / GB18030 / Big5 等）与换行符（CRLF / LF / CR / Mixed），支持实时组合筛选、浅/深/跟随系统双主题、汇总视图、即时中英切换与异步 `.xlsx` 导出。
- **技术栈**：`.NET 10.0-windows`（C# 14）原生 WPF、**无 DI 容器 / 无 `RW.Base.WPF` / 无 `RW.Icons` / 无 HandyControl / 无 DevExpress**、`UTF.Unknown`（`2.6.0`）、`ClosedXML`（`0.104.2`）。
- **目录**：
  - 根目录：`SimpleFileEncodingViewer.csproj`、`Directory.Build.props`、`App.xaml`（共享控件样式）、`App.xaml.cs`、`App.Mcp.cs`（`Debug` 专属双 WPF MCP 探针）、`MainWindow.xaml(.cs)`、`SummaryWindow.xaml(.cs)`。
  - `Themes/`：`Light.xaml`、`Dark.xaml`（浅色/深色 `DynamicResource` 调色板）。
  - `Services/`：`EncodingDetector`（BOM + 全文件流式 SIMD `Ascii.IsValid` / `Utf8.IsValid` + `ArrayPool` + UTF-16/32 无 BOM 换行扫描 + 二进制 NUL 过滤 + 中文回退）、`DirectoryScanner`（有界并行扫描 + 时间节流进度 + 可选包含忽略目录 + 目录文件计数）、`TreeFlatView`（单次 Reset 批量刷新 + 关键词/编码/换行符筛选）、`EncodingSummaryBuilder`、`ExcelExportService`（同步/异步双入口）、`FileNodeActions`、`AppSettingsService`（`System.Text.Json` 源生成持久化）、`ThemeManager`（浅/深/跟随系统热切 + Win32 原生深色标题栏）。
  - `Models/`：`FileTreeNode`（含 `EncodingCategory` / `LineEndingCategory` 语义分类）。
  - `Controls/`：`ClippingBorder`。
  - `Helpers/`：`WindowHelpers.cs`（`VisualTreeNavigation`、`TreeGridInteractions`、`WindowIconHelper`）。
  - `Localization/`：`Loc`、`LocBinder`、`LocExtension`、`LocText`、`Strings.resx` / `Strings.zh-Hans.resx`、`LocKey.tt` / `LocKey.cs`。
  - `SimpleFileEncodingViewer.Tests/`：xUnit 单元测试。
  - `Installer/`：Inno Setup 7 双架构（`Win64` / `ARM64`）安装与高 DPI 卸载脚本。
  - `Scripts/` + `PublishAll.bat`：4 包发布矩阵构建脚本（`Win64/ARM64 × Installer/Portable`、PE 头与零探针校验、`SHA256SUMS.txt` 与 `RELEASE_NOTES.md` 生成）。
  - `docs/`：暗色桌面风中英双语 GitHub Pages 静态官网与实拍产品截图。
  - `.github/`：CI / Release / Pages 三套工作流与 Issue/PR 模板。
  - `Nugets/` + `nuget.config`：仅用于 `Debug` 下双 WPF MCP 探针本地包。

---

## 2. 编码与架构硬约束

### C# 与编辑器规范（对齐 `.editorconfig`）
- **Tab 缩进（宽度 4）+ CRLF + UTF-8 无 BOM**、文件级 `namespace`、不加冗余 `this.`。
- **K&R 同行左花括号**（`csharp_new_line_before_open_brace = none`）：类、方法、控制流的 `{` 均在同一行末尾。
- **禁止使用 `var`**：局部变量一律显式声明类型（配合目标类型 `new(...)` 与集合表达式 `[]`）。
- null 判断使用 `is null` / `is not null`；`catch (Exception ex)` 中记录 `Debug.WriteLine(ex);`。
- 编译保持 **0 Warnings, 0 Errors**；`Debug` 配置接入双 WPF MCP 自托管探针（`MAX.MCP.WpfProbe` + `MAX.MCP.WpfVisualTreeInspector`），`Release` 产物必须保持 **0 探针 DLL 残留**。

### WPF 与交互红线
- **偶数字号阶梯**：所有 `FontSize` 必须使用正偶整数（`10 / 12 / 14 / 16 / 18...`），严禁出现奇数或 `.5` 小数字号。
- **共享样式与双主题画刷**：按钮、输入框、下拉框、复选框、右键菜单与 `DataGrid` 样式统一定义在 `App.xaml` 并使用 `DynamicResource` 引用 `Themes/Light.xaml` & `Dark.xaml` 键，严禁散落硬编码深浅色失效色值；树形 `DataGrid` 必须保持 `CanUserSortColumns="False"` 防打乱父子层级。
- **安全父节点遍历**：从 `OriginalSource` / `FocusedElement` 向上查找必须走 `Helpers.VisualTreeNavigation.GetParent` / `FindDataContext<T>`，禁止直接调 `VisualTreeHelper.GetParent`。
- **跨线程回 UI 与关闭清理**：回 UI 统一用 `Dispatcher.CheckAccess()` + `_ = Dispatcher.BeginInvoke(...)`，禁止在事件回调中无条件同步 `Dispatcher.Invoke`；窗口关闭时取消并释放 `CancellationTokenSource`、退订 `Loc.LanguageChanged` 与 `ThemeManager.ThemeChanged`。
- **窗口图标与深色标题栏**：窗口统一调用 `WindowIconHelper.ApplyCrispIcon(this)` 与 `ThemeManager.ApplyWindowTitleBarTheme(this)`。
- **本地化同步**：修改 `Localization/Strings.resx` 与 `Strings.zh-Hans.resx` 后，必须同步更新 `Strings.Designer.cs` 与 `Localization/LocKey.cs`。
