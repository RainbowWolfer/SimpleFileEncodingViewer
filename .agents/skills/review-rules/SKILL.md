---
name: review-rules
description: >-
  仅在用户明确点名 review-rules 或明确要求检查代码合规性、违反 rules 自查时加载，日常开发不要自动触发。
  对照 SimpleFileEncodingViewer 的 AGENTS.md、.editorconfig、偶数字号阶梯与原生 WPF 红线逐项审查代码并给出修复方案。
---

# 代码规则合规审查（SimpleFileEncodingViewer）

对照本项目根目录 `AGENTS.md` 与 `.editorconfig`，逐条审查目标代码，输出分级违规清单与修复方案。

---

## 执行流程

### Step 1 — 确认审查范围

审查目标通常为以下之一（不明确时先向用户确认）：
- 当前 `git diff`（工作区与暂存区变更）
- 用户指定的具体 `.cs` / `.xaml` / `.iss` / `.bat` 文件

### Step 2 — 逐维度系统检查

| 审查维度 | 核心必查项 |
| :--- | :--- |
| **1. C# 语法与 `.editorconfig`** | Tab 缩进（宽度 4）+ CRLF + UTF-8 无 BOM；文件级 `namespace`；**K&R 同行左花括号**；**禁止 `var`**（须显式声明局部变量类型，配合 `new(...)` 与 `[]`）；`is null` / `is not null`；火后即忘 `Dispatcher.BeginInvoke` 写 `_ = ...`；`catch (Exception ex)` 记录 `Debug.WriteLine(ex);`。 |
| **2. 检测与扫描性能红线** | `EncodingDetector` 优先使用 `ArrayPool` 与内置 SIMD `Ascii.IsValid` / `Utf8.IsValid` 避免每文件重复大数组分配；`DirectoryScanner` 进度上报须做时间节流避免 UI 消息风暴；`TreeFlatView` 批量刷新须走单次 `Reset`；大表格导出须异步执行并锁按钮。 |
| **3. WPF 布局、字号与安全遍历** | **偶数字号阶梯**：所有 `FontSize` 必须为正偶整数（`10 / 12 / 14 / 16...`），严禁奇数或小数；向上查找点击源必须用 `Helpers.VisualTreeNavigation.GetParent` / `FindDataContext<T>`，禁止直接 `VisualTreeHelper.GetParent`；共享控件样式收敛在 `App.xaml`；窗口统一调用 `WindowIconHelper.ApplyCrispIcon(this)`；禁止在回调中无条件同步 `Dispatcher.Invoke`。 |
| **4. 探针隔离与本地化** | `MAX.MCP.*` 探针引用与 `App.Mcp.cs` 必须严格隔离在 `Debug` 条件内，`Release` 零残留；新增本地化文本须同时维护 `Strings.resx`、`Strings.zh-Hans.resx` 与 `LocKey.cs`。 |

### Step 3 — 输出分级报告

按 🔴 高（运行时异常、编译警告、探针泄漏）、🟡 中（编码风格、偶数字号、重复样式）、🟢 低（可精简语法）分级列出位置、问题与修复方案。

### Step 4 — 确认后安全修复与验证

征询用户确认后执行修复，并运行 `dotnet build SimpleFileEncodingViewer.slnx -c Debug -warnaserror` 与 `dotnet test SimpleFileEncodingViewer.slnx -c Debug` 确认 **0 警告、0 错误**。
