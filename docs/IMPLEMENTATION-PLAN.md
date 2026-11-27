# PaneDeck 实施计划

| 项 | 值 |
| --- | --- |
| 文档版本 | 1.0 |
| 日期 | 2026-11-25 |
| 状态 | 已确认 |
| 目标 | macOS 多窗格文件管理器，独立实现 |
| 技术栈 | .NET 10 + Avalonia 12 + Swift 6 |
| 架构 | Apple Silicon（arm64），不做 universal |
| 最低系统 | macOS 14.0 |
| 分发 | DMG；不做 Mac App Store |
| 仓库 | https://github.com/sandrewzq/PaneDeck |

## 0. 一句话

PaneDeck 是一个从零实现的 macOS 多窗格文件管理器：一个窗口里并排多个窗格，每个窗格多个标签，围绕键盘操作和批量文件处理设计。首个可用版本（MVP，最小可用版本）先覆盖日常文件管理，再逐步补齐预览、缩略图、拖放和原生集成。

## 1. 背景与边界

旧项目 XFolder 的 C# 源码来自已发布程序的反编译，界面代码是编译后的生成代码，原生插件没有源码。它可以作为行为参考，但不能作为 PaneDeck 的代码基础。

硬性规则：

- 本仓库不接收来自 XFolder 反编译源码、生成界面代码、原生插件反汇编的任何片段。
- 旧版只作为黑盒行为参考：运行、观察、记录现象，不抄实现。
- 每个功能先写规格和验收用例，再写实现；规格没写清的功能不进开发。
- 旧仓库转为只读归档，不再推送，不再作为依赖。

这不是把旧代码换个目录，而是一个新项目。

## 2. 目标与非目标

### 2.1 目标

1. v0.1.0：可日常使用的多窗格文件管理器，能替代 Finder 的常见操作。
2. v0.2.0：补齐预览、缩略图、拖放、原生剪贴板、卷管理。
3. v1.0.0：稳定、可分发、有签名和公证件，中英文完整。

### 2.2 非目标（v1.0 之前不做）

- Windows / Linux 版本。
- Mac App Store 沙盒版本（先做直接分发的 DMG）。
- 云同步、网盘、SFTP、版本控制集成。
- 插件系统、脚本 API。
- 文件搜索索引、内容检索。
- 自动更新（v1.0 后单独评估）。
- 遥测、账号、联网功能。

## 3. 版本范围

### 3.1 v0.1.0（MVP，必须）

| 能力 | 说明 |
| --- | --- |
| 窗口与窗格 | 1 / 2 横 / 2 竖 / 4 窗格，可拖动分隔条，当前窗格有高亮边框 |
| 标签页 | 每个窗格独立标签，新建、关闭、切换、溢出滚动 |
| 列表视图 | 名称、大小、修改时间、类型四列，列宽可调，点击表头排序 |
| 导航 | 前进、后退、上一级、面包屑、路径输入、侧边栏快捷访问 |
| 选择 | 单选、多选、Shift 连选、⌘A、键盘上下移动 |
| 文件操作 | 复制、剪切、粘贴、移动、重命名、新建文件夹、移到废纸篓 |
| 冲突处理 | 替换、保留两者、跳过、全部应用、取消 |
| 进度与取消 | 大文件复制显示进度，可取消，取消后清理半成品 |
| 快捷键 | ⌘C/X/V、⌘⌫、⌘⇧N、Enter/F2、⌘T/W、⌘1–9、⌥←/→、⌃⇧←/→、F5、⌘E |
| 会话恢复 | 退出再启动，恢复窗格、标签、路径和窗口大小 |
| 设置 | 显示隐藏文件、默认视图、字号、启动时是否恢复会话 |
| 本地化 | 英文、简体中文 |
| 打包 | 本地 ad-hoc 签名的 `PaneDeck.app`，可直接启动 |

### 3.2 v0.2.0

- 目录树侧栏。
- 网格视图、图标大小调节。
- 文件图标、图片/视频/PDF 缩略图。
- QuickLook 空格预览。
- 拖放：窗格内、窗格间、与 Finder 之间。
- 原生剪贴板文件复制/剪切/粘贴。
- 挂载卷列表与推出。
- Finder 显示简介、在 Finder 中显示。
- 撤销/重做（重命名、移动、废纸篓恢复）。

### 3.3 v1.0.0

- 批量重命名。
- 压缩包浏览（zip/tar）。
- 标签、颜色标记。
- 双窗格同步浏览。
- 搜索（文件名，当前目录/递归）。
- Developer ID 签名、公证、DMG 安装包。
- 72 小时稳定性验收。

### 3.4 旧版能力对照

| 旧版能力 | PaneDeck 阶段 |
| --- | --- |
| 多窗格、混合布局 | v0.1 做 4 种，v0.2 扩展 |
| 每窗格多标签 | v0.1 |
| 目录树 | v0.2 |
| 面包屑、侧边栏 | v0.1 |
| 复制/移动/删除/撤销 | v0.1 基础，v0.2 完整 |
| 缩略图、QuickLook | v0.2 |
| 原生剪贴板、卷管理、Finder 集成 | v0.2 |
| 中英文 | v0.1 基础，v1.0 完整 |
| 121 个命令码 | 不追求数量对齐，按使用频率实现 |

## 4. 技术方案

### 4.1 技术栈

| 层 | 选型 | 说明 |
| --- | --- | --- |
| 运行时 | .NET 10 | 本机 SDK 10.0.403 |
| 界面 | Avalonia 12.x | 用 NuGet 稳定包，不再引用 `.app` 里的 DLL |
| 语言 | C# 14 | nullable 开启，新代码 0 警告 |
| MVVM | CommunityToolkit.Mvvm | `[ObservableProperty]`、`[RelayCommand]` |
| 依赖注入 | Microsoft.Extensions.DependencyInjection | 构造函数注入 |
| 日志 | Serilog + 文件 sink | 写到 `~/Library/Logs/PaneDeck/`，滚动保留 7 天 |
| JSON | System.Text.Json | 源生成器，原子写入 |
| 测试 | xUnit + Avalonia.Headless | Core 单测、界面冒烟测试 |
| 原生 | Swift 6 + AppKit | 编译为 `PaneDeckNative.dylib`，C ABI |
| CI | GitHub Actions macOS | build + test + package |

### 4.2 分层

```
PaneDeck.App            Avalonia 界面、ViewModel、快捷键、主题
      │
      ├── PaneDeck.Core 领域模型、文件系统抽象、操作引擎、设置、会话
      │
      └── PaneDeck.Native  P/Invoke 封装、句柄与内存管理
                │
                └── PaneDeckNative.dylib（Swift / AppKit）
```

依赖规则：

- `Core` 不引用 Avalonia，不引用 Native，可在纯 .NET 测试里跑。
- `App` 只通过接口调用 `Core`，不直接做文件 I/O。
- `Native` 只做封送和错误转换，不放业务逻辑。
- 所有跨层调用用 `CancellationToken`，所有 I/O 异步。

### 4.3 仓库结构

```
PaneDeck/
├── PaneDeck.sln
├── global.json
├── Directory.Build.props
├── Directory.Packages.props
├── README.md
├── docs/
│   ├── IMPLEMENTATION-PLAN.md
│   ├── FEATURE-SPEC.md
│   ├── ACCEPTANCE.md
│   └── adr/
├── src/
│   ├── PaneDeck.App/
│   ├── PaneDeck.Core/
│   └── PaneDeck.Native/
├── native/
│   └── PaneDeckNative/
│       ├── Package.swift
│       └── Sources/PaneDeckNative/
├── tests/
│   ├── PaneDeck.Core.Tests/
│   └── PaneDeck.App.Tests/
└── scripts/
    ├── dev.sh
    ├── build.sh
    ├── package.sh
    └── stress.sh
```

### 4.4 关键设计

**文件系统抽象。** `IFileSystem` 提供枚举、存在性、属性、打开流；真实实现走 `System.IO`，测试实现走内存或临时目录。排序、过滤、路径拼接都在 Core 里，可单测。

**操作引擎。** 所有写操作走同一条管线：

```
选择 → 生成计划（OperationPlan） → 冲突预检 → 执行 → 进度 → 取消/回滚 → 日志
```

`OperationPlan` 是纯数据，可在执行前展示"将复制 12 项，共 3.4 GB"。执行器负责同卷移动、跨卷复制后删除、保留时间戳、清理半成品。冲突回调返回替换/保留两者/跳过/取消。

**文件监听。** 第一版用 `FileSystemWatcher`，每个窗格一个，事件 150ms 合并，自己的操作按路径+时间窗抑制。监听器报错时触发一次全量重扫。v0.2 评估 FSEvents，接口不变。

**原生 ABI。** 统一约定：

- 字符串 UTF-8，C# 侧 `[MarshalAs(UnmanagedType.LPUTF8Str)]`。
- 返回缓冲区由调用方释放，配套 `pd_free_bytes` / `pd_free_file_list`。
- 不跨边界抛异常；返回 `int` 错误码，错误信息单独返回。
- AppKit 要求的调用在 Swift 内部切主线程，C# 侧可在后台线程调用。
- `pd_abi_version()` 返回整数，启动时校验。

v0.1 需要的最小原生面：

| 函数 | 用途 | 阶段 |
| --- | --- | --- |
| `pd_abi_version` | ABI 版本校验 | M0 |
| `pd_icon_for_path` | 文件/文件夹图标 PNG | M1 |
| `pd_free_bytes` | 释放缓冲区 | M0 |
| `pd_trash_item` | 移到废纸篓，返回废纸篓路径 | M3 |
| `pd_open_default` | 用默认程序打开 | M3 |
| `pd_reveal_in_finder` | 在 Finder 中显示 | M4 |
| `pd_clipboard_write_files` | 写入文件剪贴板，带剪切标记 | M5 |
| `pd_clipboard_read_files` | 读取文件剪贴板 | M5 |
| `pd_free_file_list` | 释放文件列表 | M5 |
| `pd_quicklook_toggle` | QuickLook 预览 | M5 |
| `pd_volume_list` / `pd_volume_eject` | 卷列表与推出 | M5 |

**设置与会话。** `settings.json`、`session.json` 都在 `~/Library/Application Support/PaneDeck/`。写入用临时文件 + 原子替换；带 `schemaVersion`，升级时迁移。损坏时备份原文件并回落到默认值，不静默丢配置。

**错误处理。** 统一 `OperationResult` / `OperationError`，禁止空 `catch`。未处理异常写 `crash.log` 并弹窗，不自动重启。日志带操作 ID，便于把界面报错和文件操作对上。

### 4.5 构建与运行

```bash
dotnet restore
dotnet build PaneDeck.sln -c Debug
dotnet run --project src/PaneDeck.App
dotnet test

cd native/PaneDeckNative && swift build -c release
./scripts/package.sh   # 产出 build/PaneDeck.app，ad-hoc 签名
```

### 4.6 打包

```
PaneDeck.app/
├── Contents/
│   ├── Info.plist
│   ├── MacOS/PaneDeck
│   ├── Frameworks/PaneDeckNative.dylib
│   └── Resources/AppIcon.icns
```

- `Info.plist` 写 `LSMinimumSystemVersion 14.0`、`NSDesktopFolderUsageDescription`、`NSDocumentsFolderUsageDescription`、`NSDownloadsFolderUsageDescription`、`NSAppleEventsUsageDescription`。
- 本地开发用 `codesign --force --deep --sign -`。
- 分发用 Developer ID，`--options runtime`，从内到外签名，再 `notarytool` 公证、`stapler` 装订。
- 只做 arm64，不做 universal；所有版本都只支持 Apple Silicon。
- 最低系统版本 14.0；使用 macOS 15 及以上才有的 API 必须 `if #available` 判断，否则不用。

## 5. 里程碑

排期是基线，不是承诺；每个阶段的退出条件不达标就顺延，不压缩测试。

| 阶段 | 时间 | 交付 | 退出条件 |
| --- | --- | --- | --- |
| M0 骨架 | 11/25–11/26 | 解决方案、三个项目、CI、日志、设置、打包脚本、原生 spike | `./scripts/dev.sh` 能启动签名 app；`dotnet test` 绿；CI 绿；图标+废纸篓调用成功 |
| M1 单窗格 | 11/27–12/01 | 列表、导航、面包屑、侧边栏、排序、隐藏文件、多选、重命名 | 打开 1 万文件目录不卡死；导航和重命名可用 |
| M1.5 多窗口 | 11/25–11/26 | 独立窗口、⌘N/⌘W、每窗独立会话、窗口位置/尺寸恢复 | 两个窗口独立导航；重启恢复 2 窗；关闭一个进程不退出，关闭最后窗口退出 |
| M2 多窗格 | 12/02–12/08 | 4 种布局、活动窗格、每区多标签、分隔条、跨区快捷键、会话 v5 | 1/2/4 布局可用；标签切换保留路径/历史；分隔条可拖动并恢复；重启恢复标签与比例 |
| M3 文件操作 | 12/09–12/15 | 操作引擎、复制/移动/废纸篓/新建、冲突、进度、取消、基础撤销 | 冲突四种分支正确；复制/移动/废纸篓/新建/撤销可用；v0.5.0 发布 |
| M4 树与拖放 | 12/16–12/22 | 目录树、拖放、右键菜单、打开方式、Finder 显示 | 窗格间拖放、从 Finder 拖入、右键菜单可用 |
| M5 原生能力 | 12/23–01/05 | 缩略图、QuickLook、文件剪贴板、卷管理、监听加固 | 空格预览；跨 app 复制文件；U 盘推出 |
| M6 发布 | 01/06–01/16 | 中英文、设置界面、性能、签名公证、文档 | DMG 可安装；公证通过；72 小时不崩；v1.0.0 |

版本节点：M1.5 发 v0.2.0 多窗口预览；M2 布局预览发 v0.3.0；M2 标签页发 v0.4.0；M2 分隔条/快捷键发 v0.4.1；M3 结束发 v0.5.0；M5 结束发 v0.6.0；M6 结束发 v1.0.0。

### 5.1 M0 任务清单

- [x] `global.json` 锁定 SDK 10.0.403，`rollForward: latestFeature`。
- [x] 三个项目 + 两个测试项目，中央包管理。
- [x] `Directory.Build.props`：nullable、LangVersion 14、分析器、新代码 0 警告。
- [x] App 骨架：空窗口、标题、版本号、DI、Serilog、全局异常处理。
- [x] 设置服务：读写、原子写、损坏回落。
- [x] 原生 spike：Swift dylib 导出 `pd_abi_version`、`pd_icon_for_path`、`pd_trash_item`；C# 调用并显示图标。
- [x] `scripts/dev.sh`、`package.sh`、`Info.plist`、ad-hoc 签名。
- [ ] GitHub Actions：restore、build、test、package（工作流已写，待远端首次运行）。
- [x] `docs/FEATURE-SPEC.md`、`docs/ACCEPTANCE.md` 初版。

### 5.2 M1 任务清单

- [x] 文件列表：四列、虚拟化、排序、隐藏文件；列宽固定，拖拽调宽留到 M2。
- [x] 异步加载：切换目录取消上一次枚举，加载态/空态/错误态。
- [x] 导航历史、面包屑、路径输入、侧边栏（个人目录、桌面、下载、文稿、外接卷）。
- [x] 选择模型：单选、多选、Shift 连选（ListBox 原生）、键盘移动、⌘A。
- [x] 重命名：就地编辑、F2 进入、非法字符校验、冲突提示。
- [x] 图标：原生取图标 + 内存缓存（按路径+尺寸）。
- [x] 键盘：上下左右、Enter、Backspace、⌘↑、⌘[ / ⌘]、F2。
- [x] 性能基线：1 万文件核心枚举 140 ms（Release，测试机）；首屏滚动人工确认，自动化测量留到 M6。

### 5.2.1 M1.5 多窗口任务清单

- [x] 会话模型升级到 v2：窗口列表，每窗路径、位置、尺寸、最大化；旧版单窗 JSON 自动迁移。
- [x] `WindowManager`：新建、恢复、级联定位、关闭时持久化、最后一个窗口关闭才退出。
- [x] 每窗独立 `MainWindowViewModel` 与左右窗格；标题追加窗口编号。
- [x] 标题栏 `＋ 新窗口` 与 ⌘N；⌘W 关闭当前窗口。
- [x] 最小尺寸 1100×600，避免窄窗把路径框和名称列压到不可用。
- [x] 测试：两窗会话往返、旧版迁移、损坏回落；Core 24 + App 20 = 44。
- [ ] 原生菜单栏 `File > New Window` / `Close Window`（当前是窗口内按钮和快捷键）。

### 5.3 M2 任务清单

- [x] 窗格容器：1 / 左右 2 / 上下 2 / 4；分隔条拖动与最小窗格限制。
- [x] 标签：新建、关闭、切换、关闭最后一个标签的行为；标签栏溢出滚动。
- [x] 活动窗格：焦点、蓝框、点击激活；跨区域键盘路由待做。
- [x] 跨窗格快捷键：⌥←/→、⌃⇧←/→/↑/↓、⌘1–9。
- [x] 会话 v5：窗口列表、每窗布局、4 条区域路径、每区标签路径/活动标签、分隔条比例、活动区域、窗口 frame；原子写。
- [ ] 会话扩展：每个区域的滚动位置。
- [x] 窗口状态：最小尺寸 1100×600；全屏和关闭确认待做。

### 5.4 M3 任务清单

- [x] `OperationPlan` 与执行器：复制、移动、删除、新建文件夹。
- [x] 同卷移动、跨卷复制后删除、时间戳保留、半成品清理（Core 测试覆盖）。
- [x] 冲突对话框：替换、保留两者、跳过、全部应用、取消。
- [x] 进度：总量、当前项、取消；速度/剩余时间未做。
- [x] 撤销：重命名、移动、新建；废纸篓恢复（记录原路径与废纸篓路径）。
- [x] 错误提示：权限拒绝、磁盘满、路径过长、名称非法（操作日志未落盘）。
- [ ] 1 GB 文件与 1 万小文件两组压力测试（1 万小文件已有 Core 枚举基线；1 GB 复制未跑）。

### 5.5 M4–M6 任务清单

- [ ] M4：目录树（懒加载）、拖放（内部/外部/跨窗格）、右键菜单、打开方式、Finder 显示。
- [ ] M5：缩略图（图片/视频/PDF）、QuickLook、原生剪贴板、卷列表/推出、FSEvents 评估。
- [ ] M6：i18n 全量、设置界面、无障碍标签、性能收口、签名公证、DMG、发布文档。

## 6. 验收标准

### 6.1 功能验收（示例）

- 给定一个 1 万文件的目录，打开后首屏 1.5 秒内出现，滚动不白屏。
- 给定两个窗格，按 ⌃⇧→ 后焦点移到右窗格，高亮边框同步。
- 给定复制冲突，选择"保留两者"后，目标目录同时存在原文件和带后缀的副本。
- 给定一个被外部删除的文件，监听事件到达后 500ms 内该行消失。
- 给定 3 个标签，退出再启动，标签、路径、活动标签一致。
- 给定 1 GB 复制，取消后 200ms 内停止，目标目录不残留半成品。
- 给定只读目录，新建文件夹失败时给出可读错误，不崩溃、不静默。

### 6.2 性能指标

| 指标 | 目标 |
| --- | --- |
| 冷启动到可交互 | P95 < 1.5s |
| 1 万文件目录首屏 | < 1.5s |
| 滚动 | 稳定 60fps，无明显掉帧 |
| 常驻内存（1 万条目） | < 300MB |
| 1 GB 顺序复制 | ≥ 100MB/s（本机 SSD） |
| 取消响应 | < 200ms |
| 空闲 CPU | < 1% |

### 6.3 稳定性

- 连续运行 72 小时，执行日常操作，不崩溃、不泄漏。
- 1000 次快速创建/删除临时文件，界面最终一致，`crash.log` 为空。
- 断网、只读卷、权限拒绝、磁盘满四类错误路径都有提示。

### 6.4 测试矩阵

| 场景 | 必测 |
| --- | --- |
| APFS 本地盘 | 是 |
| exFAT U 盘 | 是 |
| SMB 网络卷 | v0.2 |
| 只读目录 | 是 |
| 符号链接、别名 | 是 |
| Unicode、长文件名、大小写 | 是 |
| 1 万文件、深层目录 | 是 |
| 无权限目录（TCC 拒绝） | 是 |

### 6.5 完成定义（每个任务）

代码 + 单测/集成测试 + 手动验收记录 + 文档更新 + 0 新警告 + CI 绿，才算完成。缺一项不算。

## 7. 测试策略

| 层级 | 内容 | 工具 |
| --- | --- | --- |
| 单元 | 路径、排序、过滤、计划生成、冲突策略、设置迁移 | xUnit |
| 集成 | 临时目录复制/移动/删除、监听收敛、会话读写 | xUnit + 临时目录 |
| 界面 | 启动、打开目录、切窗格、快捷键、空态/错误态 | Avalonia.Headless |
| 原生 | 图标、废纸篓、剪贴板、QuickLook | Swift XCTest + C# 冒烟 |
| 压力 | 1 万文件、1000 次快速增删、1 GB 复制 | `scripts/stress.sh` |
| 手工 | 测试矩阵、安装/卸载、权限弹窗 | `docs/ACCEPTANCE.md` |

## 8. 风险与应对

| 风险 | 概率/影响 | 应对 |
| --- | --- | --- |
| 原生 ABI 不稳定 | 高/高 | M0 先做图标+废纸篓 spike；接口薄、版本号校验；失败可回退托管实现 |
| QuickLook 集成复杂 | 中/高 | M0 做技术验证；失败回退 `qlmanage -p` |
| TCC 权限弹窗与拒绝 | 高/中 | Info.plist 用途说明；首次访问引导；拒绝时给可操作提示 |
| 监听竞态与漏事件 | 高/高 | 150ms 合并、自己的操作抑制、错误时全量重扫、压力脚本 |
| 1 万文件性能 | 中/中 | 从 M1 就虚拟化；每阶段测基线，不后补 |
| 范围膨胀 | 高/高 | MVP 清单锁定；新需求进 backlog，不插队 |
| 打包/签名/公证 | 中/高 | M0 就出可启动 app；M6 前完成签名演练 |
| Avalonia 在 macOS 的细节（输入法、拖放、菜单） | 中/中 | M0–M1 做输入法和拖放 spike；问题早暴露 |
| 旧代码污染 | 高/高 | 禁止复制；规格先行；评审清单检查来源 |

## 9. 工程规范

- 分支：`main` 保护，功能分支 + PR；PR 不超过 400 行，必须带测试。
- 提交：一个提交只做一件事；提交信息写"做了什么、为什么"。
- 代码：nullable 开启；禁止空 `catch`；禁止 `.Result` / `.Wait()`；所有 I/O 带 `CancellationToken`。
- 线程：界面更新只在 `Dispatcher.UIThread`；Core 不碰 UI 线程。
- 日志：结构化，带操作 ID；用户可见错误必须同时进日志。
- 依赖：能不加就不加；新增依赖要有 ADR，许可证限 MIT / Apache-2.0 / BSD。
- 文档：每个阶段更新 `FEATURE-SPEC.md` 和 `ACCEPTANCE.md`；架构决策写 `docs/adr/`。
- 版本：当前 `0.5.1`（M3 文件操作，补 TCC 等待与图标异步加载）；语义化版本，每个里程碑打 tag。

## 10. 决策记录（ADR 摘要）

| 编号 | 决策 | 理由 |
| --- | --- | --- |
| ADR-001 | 用 Avalonia，不用 SwiftUI 全重写 | 复用 C# 经验；界面结构迭代快；保留跨平台可能 |
| ADR-002 | 原生能力走 Swift dylib + C ABI | AppKit/QuickLook 用 Swift 写最短；边界清晰、可单测 |
| ADR-003 | 独立实现，不复制旧代码 | 旧代码是反编译产物；复制会让新项目失去独立性 |
| ADR-004 | 自绘虚拟化列表，不用 DataGrid | 文件列表需要列宽、排序、图标、内联重命名，自绘可控 |
| ADR-005 | 第一版用 FileSystemWatcher | 托管、跨平台、够用；接口留好，v0.2 可换 FSEvents |
| ADR-006 | 本地化用嵌入式 JSON，不用 resx | 运行时可切换、易 diff、无需设计器 |

## 11. 已确认与待定

已确认（2026-11-25）：

| 项 | 决定 |
| --- | --- |
| 架构 | 只支持 Apple Silicon（arm64），不做 universal |
| 最低系统 | macOS 14.0 |
| 分发 | 只做 DMG，不做 Mac App Store |
| v0.1 签名 | 本地 ad-hoc，Developer ID 和公证放到 M6 |

仍待定：

1. 是否在 v1.0 引入 Sparkle 自动更新？默认不引入，先手动更新。
2. PaneDeck 的许可证与公开策略？公开前单独定。

## 12. 下一步

1. 评审本计划，确认范围、排期和技术栈。
2. 开始 M0：建解决方案、三个项目、CI、打包脚本、原生 spike。
3. 写 `FEATURE-SPEC.md` 的 v0.1 部分和 `ACCEPTANCE.md` 的 20 条用例。
4. M0 退出条件全部满足后，进入 M1。

## 13. M0 完成记录（2026-11-25）

- 解决方案：`PaneDeck.sln`，三个源项目 + 两个测试项目，中央包管理，`TreatWarningsAsErrors`。
- 应用：双窗格列表、进入/返回/刷新、原生状态、Serilog、DI、全局异常处理、会话恢复。
- 原生：`libpanedeck_native.dylib`（arm64），导出 ABI 1、图标、可用空间、废纸篓；xunit 覆盖 ABI/空间/废纸篓。
- 构建：Debug/Release 0 警告 0 错误；11 个测试通过。
- 打包：`dist/PaneDeck.app` 与 `dist/PaneDeck-0.5.1-arm64.dmg`，ad-hoc 签名校验通过。
- 遗留：双击/回车/按钮点击的 UI 自动化未接，M1 补 headless 测试；TCC 保护目录首次访问需用户授权。
