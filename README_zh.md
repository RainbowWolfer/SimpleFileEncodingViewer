<div align="center">

<img src="docs/images/logo.png" alt="Simple File Encoding Viewer Logo" width="104" height="104" />

# Simple File Encoding Viewer

**用于递归扫描目录、直观检查文本文件编码、BOM 与换行符的 Windows 轻量只读工具。**

*基于 .NET 10 与 WPF 原生构建，覆盖 x64 与 ARM64，支持树形组合筛选、分类汇总与 Excel 报告导出。*

[English](README.md) | 简体中文

[![CI](https://github.com/RainbowWolfer/SimpleFileEncodingViewer/actions/workflows/ci.yml/badge.svg)](https://github.com/RainbowWolfer/SimpleFileEncodingViewer/actions/workflows/ci.yml)
[![Latest Release](https://img.shields.io/github/v/release/RainbowWolfer/SimpleFileEncodingViewer?include_prereleases&style=flat-square)](https://github.com/RainbowWolfer/SimpleFileEncodingViewer/releases/latest)
[![Downloads](https://img.shields.io/github/downloads/RainbowWolfer/SimpleFileEncodingViewer/total?style=flat-square)](https://github.com/RainbowWolfer/SimpleFileEncodingViewer/releases)
[![Platform](https://img.shields.io/badge/Platform-Windows%2010%2F11%20(x64%20%7C%20ARM64)-0078D6?style=flat-square&logo=windows)](https://github.com/RainbowWolfer/SimpleFileEncodingViewer/releases)
[![.NET](https://img.shields.io/badge/.NET-10.0%20WPF-512BD4?style=flat-square&logo=dotnet)](https://dotnet.microsoft.com/)
[![License](https://img.shields.io/github/license/RainbowWolfer/SimpleFileEncodingViewer?style=flat-square)](LICENSE)

[官网](https://rainbowwolfer.github.io/SimpleFileEncodingViewer/) · [下载](https://github.com/RainbowWolfer/SimpleFileEncodingViewer/releases/latest) · [社区讨论](https://github.com/RainbowWolfer/SimpleFileEncodingViewer/discussions) · [反馈 Bug](https://github.com/RainbowWolfer/SimpleFileEncodingViewer/issues/new?template=bug_report.yml) · [功能建议](https://github.com/RainbowWolfer/SimpleFileEncodingViewer/issues/new?template=feature_request.yml) · [更新日志](CHANGELOG.md)

</div>

---

## 界面预览

<p align="center">
  <img src="docs/images/overview-dark.png" alt="深色主题目录树展示文件编码、BOM 与换行符语义高亮" width="900" />
  <br />
  <sub><b>语义化目录树总览</b>：常规 <code>UTF-8</code> 与 <code>ASCII</code> 保持中性灰，历史代码页（<code>GBK</code>）、<code>UTF-8 BOM</code> / <code>UTF-16</code> 与 <code>Mixed</code> 混用换行符清晰醒目。</sub>
</p>

<p align="center">
  <img src="docs/images/filter-light.png" alt="浅色主题与简体中文下按关键词、编码与换行符组合筛选" width="900" />
  <br />
  <sub><b>浅色主题与实时组合筛选（<code>Ctrl+F</code>）</b>：按路径关键词、编码与换行符即时过滤，并自动保留命中文件的父级目录层级。</sub>
</p>

<p align="center">
  <img src="docs/images/summary-dark.png" alt="深色主题下的编码与换行符分类汇总窗口" width="900" />
  <br />
  <sub><b>分类汇总与联动反查</b>：按字符编码与换行符分组查看文件数量，右键任意分组即可一键跳回主窗口筛选对应类别。</sub>
</p>

---

## 支持的编码与换行符检测

所有文件均以非独占只读共享模式（`FileShare.ReadWrite`）读取，扫描过程绝不改动源文件任何字节，也不会锁死正在被编辑器、编译器或 Git 操作的目录。

| 检测维度 | 覆盖范围 | 说明 |
| --- | --- | --- |
| **Unicode 与 ASCII** | `ASCII` · `UTF-8` · `UTF-8 BOM` · `UTF-16 LE/BE` · `UTF-32 LE/BE` | 精确识别 BOM 字节序标记，利用 `.NET 10` 硬件向量化 `Ascii.IsValid` 与 `Utf8.IsValid` 做全文件流式校验，并支持识别无 BOM 的 `UTF-16 LE/BE` 文件 |
| **中文、东亚与历史代码页** | `GB18030` · `GBK` · `GB2312` · `Big5` · `Shift_JIS` · `EUC-JP` · `EUC-KR` · `Windows-1252` · `ISO-8859-1` | 结合 `UTF.Unknown` 统计模型与中文编码双字节/四字节区间及常用汉字打分规则，准确细分 `GB2312`、`GBK`、`GB18030` 与繁体 `Big5` |
| **换行符与二进制过滤** | `CRLF` · `LF` · `CR` · `Mixed` · `无` | 按单字节、`UTF-16` 双字节与 `UTF-32` 四字节原生步长流式扫描全文件，准确捕获 64 KB 之后出现的混用换行符，并通过 NUL 字节检测自动过滤无扩展名二进制文件 |

---

## 核心功能

- **多核递归扫描与构建目录降噪**
  - 多核并行遍历代码、脚本、配置、标记语言与纯文本文档目录，提供实时进度显示并支持按 `Esc` 随时中止。
  - 默认跳过 `bin`、`obj`、`node_modules`、`.git`、`.vs`、`.idea`、`packages`、`dist`、`build`、`.svn`、`__pycache__` 等构建与版本控制目录，需要全量排查时可直接在工具栏勾选纳入。
  - 内置 90+ 种常见文本扩展名与无扩展名工程文件（`Dockerfile`、`Makefile`、`CMakeLists.txt`、`LICENSE`、`README`）识别规则，自动剔除二进制文件干扰。
- **语义化树形视图与实时组合筛选**
  - 可折叠目录树同时展示各文件夹的文本文件总数，以及每个文件的编码、换行符、置信度 / BOM 标记与判定依据。
  - 支持按文件名或路径关键词（`Ctrl+F`）、编码下拉框与换行符下拉框实时组合过滤，保留命中节点的完整父目录路径。
- **分类汇总窗口与双工作表 `.xlsx` 导出**
  - 点击 **汇总** 打开分组统计窗口，按字符编码和换行符两个维度查看各类文件数量与明细；在任意分组上右键选择 **“在主窗口中筛选”** 即可直接回主表单独检视该组文件。
  - 按 `Ctrl+E` 将扫描结果导出为标准 Excel `.xlsx` 工作簿，内含带缩进层级的目录清单表（`文件明细`）与分组汇总表（`编码汇总`），自动冻结表头并适配最佳列宽。
- **资源管理器集成与桌面工作流**
  - 支持 `Ctrl+O` 选择目录、拖拽任意文件夹或文件入窗、命令行传参启动，以及在资源管理器文件夹右键菜单点击 **“使用简易文件编码查看器扫描编码”** 直接启动。
  - 双击文件行（或通过右键菜单）可使用系统默认程序打开文件、在资源管理器中高亮定位，或一键复制完整路径（`Ctrl+C`）与文件名。
  - 支持 **跟随系统 / 浅色 / 深色** 主题热切换（同步适配 Windows 11 原生深色标题栏）与 **简体中文 / English** 界面即时热切换。

---

## 常用快捷键

| 操作 | 快捷键 / 交互方式 |
| --- | --- |
| 选择目录开始扫描 | `Ctrl+O`（或直接将文件夹拖入窗口） |
| 重新扫描当前目录 | `F5`（或在路径栏按 `Enter`） |
| 中止正在进行的扫描 · 清除当前筛选条件 | `Esc` |
| 聚焦文件名 / 路径筛选输入框 | `Ctrl+F` |
| 导出 `.xlsx` 双工作表扫描报告 | `Ctrl+E` |
| 复制当前选中文件或目录的完整路径 | `Ctrl+C`（焦点不在文本输入框内时） |
| 展开/折叠目录 · 用默认程序打开文件 | 双击对应行 |
| 关闭汇总窗口 | `Esc` |

---

## 下载

### 系统要求
- Windows 10（19041 及以上）或 Windows 11，原生支持 **x64** 与 **ARM64**。

### 该下哪个文件？
每个 [Release](https://github.com/RainbowWolfer/SimpleFileEncodingViewer/releases/latest) 固定提供 4 个可执行文件，按下面两步选择即可：

1. **x64 还是 ARM64？** 绝大多数电脑选 `Win64`（x64）；高通骁龙笔记本或二合一平板（如 Surface Pro 11）选 `ARM64`。
2. **安装版还是单文件便携版？**
   - **安装版（Installer，约 7–8 MB）** 是体积小巧的框架依赖安装包：如果电脑尚未安装 [.NET 10 桌面运行时](https://dotnet.microsoft.com/download/dotnet/10.0)，安装向导会自动下载并装好；默认安装到 `C:\Program Files\RainbowWolfer\Simple File Encoding Viewer\`，创建开始菜单快捷方式，并可按需向资源管理器文件夹右键菜单添加 **“使用简易文件编码查看器扫描编码”**。
   - **便携版（Portable，约 73–78 MB）** 是内置完整 .NET 10 运行时的自包含单文件 `.exe`：无需安装、无需管理员权限，放到任意文件夹或 U 盘双击即可运行。

| 文件 | 说明 |
| --- | --- |
| `SimpleFileEncodingViewer_V*_Win64_Installer.exe` | x64 安装版，框架依赖（**绝大多数电脑推荐下载**，约 7.9 MB） |
| `SimpleFileEncodingViewer_V*_Win64_Portable.exe` | x64 单文件便携版 `.exe`，自包含免安装（约 77.7 MB） |
| `SimpleFileEncodingViewer_V*_ARM64_Installer.exe` | ARM64 安装版，框架依赖（**骁龙本 / Surface Pro 推荐**，约 7.2 MB） |
| `SimpleFileEncodingViewer_V*_ARM64_Portable.exe` | ARM64 单文件便携版 `.exe`，自包含免安装（约 72.9 MB） |

> [!NOTE]
> **关于 Windows SmartScreen 提示**：本项目未购买商业代码签名证书，首次运行时 Windows 可能会弹出 *“Windows 已保护你的电脑”*，点击 **“更多信息 → 仍要运行”** 即可。所有发行包均由 GitHub Actions 从公开源码自动编译生成，可通过 `SHA256SUMS.txt` 校验文件哈希。

---

## 关于这个项目

- **为什么做这个工具**：在 Windows 上维护混合了 C#、C++、脚本与多语言资源的代码仓库时，偶尔混入的 `GBK` 文件、意外带上的 `UTF-8 BOM` 或 `CRLF` / `LF` 混用换行符经常导致跨平台构建报错或 Git diff 污染。因此做了一个专注“安全只读巡检”的小工具，几秒钟就能把整个目录树的编码与换行符摸清楚。
- **个人项目**：按我自己日常在台式机与 Surface Pro 上的开发巡检习惯打磨并开源出来，功能保持克制纯粹，聚焦快速扫描、清晰筛选和导出报告。
- **开发方式**：项目早期手写完成，近期升级至 `.NET 10` 时结合了 AI 编程助手协作；整体架构、编码识别边界与桌面交互细节由我把控，并通过严格的 `.editorconfig` 编码规范、零警告编译门禁与 xUnit 单元测试把关。*（软件本身是 100% 纯本地离线桌面工具，零遥测、无任何联网请求。）*

---

## 从源码构建

### 环境要求
- Windows 10（19041+）或 Windows 11
- [.NET 10 SDK](https://dotnet.microsoft.com/download)
- 可选：Visual Studio 2026 或 JetBrains Rider
- 可选（编译安装包）：[Inno Setup 7](https://jrsoftware.org/isinfo.php)

### 编译与测试

```powershell
git clone https://github.com/RainbowWolfer/SimpleFileEncodingViewer.git
cd SimpleFileEncodingViewer

dotnet restore SimpleFileEncodingViewer.slnx
dotnet build SimpleFileEncodingViewer.slnx -c Release -warnaserror
dotnet test SimpleFileEncodingViewer.slnx -c Release
```

### 打包脚本

- `Scripts\Build Release Matrix.bat`：一次生成全部 4 个发行包（`Win64` / `ARM64` × `Installer` / `Portable`），自动校验 PE 架构头与零调试探针残留，并输出 `SHA256SUMS.txt` 与 `bin\Publish\RELEASE_NOTES.md`（GitHub Actions 自动发版直接调用此脚本）。
- `PublishAll.bat`：本地一键打包入口（若本机未安装 Inno Setup 7，会自动回退为仅构建双架构单文件便携版）。
- `Installer\Build Installer.bat`：使用 Inno Setup 7 将已发布目录编译为多语言安装包，支持 `--arch x64|arm64`、`--version`、`--input-dir`、`--no-pause`。

---

## 参与贡献与安全反馈

欢迎提交 Bug 报告、特殊编码样本、检测准确性改进与翻译建议。提交前请先阅读 [CONTRIBUTING.md](CONTRIBUTING.md)、[行为准则](CODE_OF_CONDUCT.md) 和 [SECURITY.md](SECURITY.md)。

---

## 开源协议

[MIT License](LICENSE)
