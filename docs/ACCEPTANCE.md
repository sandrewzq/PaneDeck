# PaneDeck 验收记录（M3 文件操作）

| 项 | 值 |
| --- | --- |
| 版本 | 0.5.1-M3 |
| 日期 | 2026-11-25 |
| 环境 | Apple Silicon，macOS 14+，Xcode Command Line Tools，.NET SDK 10.0.403 |

## 1. 自动化检查

| 编号 | 检查 | 命令 | 期望 | 状态 |
| --- | --- | --- | --- | --- |
| A1 | 原生库编译 | `./scripts/build-native.sh` | 生成 `artifacts/native/libpanedeck_native.dylib`，`lipo -info` 显示 arm64 | 通过 |
| A2 | 解决方案构建 | `dotnet build PaneDeck.sln -c Release` | 0 警告 0 错误 | 通过 |
| A3 | 单元测试 | `dotnet test PaneDeck.sln -c Release` | 全部通过 | 通过（Core 42 + App 32 = 74） |
| A4 | 原生 ABI | `dotnet test --filter NativePlugin` | ABI=1，free bytes>0，trash 成功 | 通过 |
| A5 | 打包 | `./scripts/package.sh` | 生成 `dist/PaneDeck.app` 和 `dist/PaneDeck-0.5.1-arm64.dmg`，codesign 校验通过 | 通过（SHA-256 `1c6c3f8d16b137fd78fdb5252fe31944a54e1a81ac1eca758fd11141e9d13c49`） |

## 2. 手动检查

| 编号 | 检查 | 步骤 | 期望 | 状态 |
| --- | --- | --- | --- | --- |
| M1 | 启动 | `open -g -n dist/PaneDeck.app` | 出现四窗格窗口，标题含布局和活动目录 | 通过（1280×832，标题 `四窗格 · 用户目录`） |
| M2 | 单窗格按钮 | 点击布局 `1` | 只显示 PANE 1，占满内容区，按钮蓝色 | 通过（截图 `/tmp/panedeck-layout-single.png`） |
| M3 | 左右双窗格 | 点击 `2▥` | PANE 1 左、PANE 2 右，各半宽 | 通过（截图 `/tmp/panedeck-layout-two-columns.png`） |
| M4 | 上下双窗格 | 点击 `2▤` | PANE 1 上、PANE 2 下，各半高 | 通过（截图 `/tmp/panedeck-layout-two-rows.png`） |
| M5 | 四窗格 | 点击 `4⊞` | PANE 1–4 按 2×2 排布 | 通过（截图 `/tmp/panedeck-layout-quad.png`、`/tmp/panedeck-m2-quad.png`） |
| M6 | 隐藏区域保路径 | 四窗格→单窗格→四窗格 | PANE 2–4 的路径仍在 | 通过（`LayoutSwitch_ShowsRequestedRegionsAndKeepsPanePaths`） |
| M7 | 会话 v5 保存 | 四窗格关闭窗口后看 `session.json` | `version:5`、`layout:3`、4 项 `panePaths`、`paneTabs`、`activeTabIndices`、`columnRatio`、`rowRatio` | 通过（PANE 1 保存 3 个标签，活动标签下标 2，比例 0.486/0.605） |
| M8 | 会话 v5 恢复 | 重启应用 | 恢复四窗格、每区标签、活动标签、活动目录和分隔条比例 | 通过（PANE 1 恢复 3 个标签；比例恢复截图 `/tmp/panedeck-splitter-restored.png`） |
| M9 | 多窗口回归 | 点击 `＋ 新窗口` | 第二窗出现，标题带 `（窗口 2）`，位置偏移 40px | 通过（窗口 85336/85360） |
| M10 | 最小尺寸 | 把窗口拖窄 | 不低于 1100×600 | 通过（约束在 XAML） |
| M11 | 活动区域 | 点击 PANE 2 | 边框和标题切到 PANE 2 | 逻辑通过（`LayoutSwitch` 设置 activeIndex=2）；真实鼠标点击未自动化 |
| M12 | 列表与导航 | 四列、排序、隐藏文件、历史、面包屑、路径输入 | 与 M1 一致 | 通过（M1 验收项继续有效） |
| M13 | 选择与重命名 | 普通点击单选；⌘/⇧ 多选；F2；Enter/Esc | 普通点击不保留旧选择；多选可删除多项 | 通过（选择诊断：普通点击后 `SelectionChanged` 为 1 项；多选仍可用） |
| M14 | 1 万文件 | `Read_TenThousandEntries...` | 枚举完成且不超时 | 通过（Release 约 140 ms，断言 <1500 ms） |
| M15 | Headless XAML | `dotnet test --filter HeadlessSmoke` | PaneView 加载、路径框绑定、选择同步、重命名编辑态 | 通过（1 个） |
| M16 | 打包启动 | `open dist/PaneDeck.app` | 应用启动，日志写入，版本 0.5.1 | 通过（`Info.plist` 0.5.1，窗口截图显示 v0.5.1） |
| M17 | 标签页 | ⌘T 新建、⌘W 关闭、⌃Tab 切换；重启 | 每区多标签；切换保留路径和历史；会话恢复标签 | 通过（截图 `/tmp/panedeck-tabs-two.png`；会话 JSON `paneTabs` 3 项，`activeTabIndices` 2） |
| M18 | 分隔条拖动 | 拖四窗格中间竖线向左、横线向下；退出 | 区域宽度/高度变化；`session.json` 写入比例；重启保持 | 通过（`columnRatio` 0.486、`rowRatio` 0.605；截图 `/tmp/panedeck-splitter.png`、`/tmp/panedeck-041.png`） |
| M19 | 跨区快捷键 | ⌥→、⌃⇧↓、⌘2 | 活动区域切换；当前区域第 2 个标签选中 | 通过（PANE 2/PANE 4 蓝框；PANE 1 第二个标签下划线；截图 `/tmp/panedeck-shortcuts.png`、`/tmp/panedeck-tab-shortcut.png`） |
| M20 | 复制粘贴 | 左窗格选 `a.txt` → ⌘C → 右窗格 → ⌘V | 目标出现 `a.txt` | 通过（截图 `/tmp/panedeck-m3-pasted.png`） |
| M21 | 新建文件夹 | ⌘⇧N，输入 `m3-folder` | 当前目录出现新文件夹 | 通过（截图 `/tmp/panedeck-m3-newfolder.png`） |
| M22 | 删除确认 | 单击 `a.txt`，⌘⌫ | 确认框显示 1 项 | 通过（截图 `/tmp/panedeck-m3-confirm4.png`） |
| M23 | 删除与撤销 | 确认后检查目录，再 ⌘Z | `a.txt` 进入废纸篓；撤销后恢复 | 通过（删除后仅剩 `m3-folder`；撤销后 `a.txt` 恢复） |
| M24 | 冲突分支 | Core 测试覆盖 | 保留两者/替换/跳过/全部应用/取消 | 通过（`FileOperationServiceTests` 6 个冲突用例） |
| M25 | 操作进度 | 复制/移动时观察进度条与取消 | 进度更新，取消清理半成品 | 逻辑通过（`OperationProgress` 与取消测试）；大文件 UI 未自动化 |

## 3. 退出标准

A1–A5 全部通过；M1–M10、M12–M25 通过；M11 的点击切换由 ViewModel 单测覆盖，真实鼠标事件未自动化；M25 只验证逻辑与取消，1 GB 实际复制未跑。启动后 10 分钟内无未处理异常。

## 4. 结论

M3 文件操作达标：活动区域内可复制、剪切、粘贴、移到废纸篓、新建文件夹、撤销；冲突支持保留两者/替换/跳过/全部应用；删除走原生废纸篓并记录路径；单级撤销覆盖复制、移动、废纸篓、新建和重命名；进度条与取消已接入；普通点击恢复单选，⌘/⇧ 多选仍可用；74 个自动化测试全绿，DMG 打包和启动有证据。

遗留：

- 标签页只保存路径/历史/排序/隐藏文件，选中项和滚动位置不保存。
- 撤销只有单级；没有重做、操作日志、跨窗口撤销。
- 1 GB 复制取消、磁盘满、路径过长未做实际压力测试；错误分支由 Core 单测覆盖。
- 真实鼠标点击活动区域未做自动化；`AXPress` 对列表区域只触发滚动区，不产生 Avalonia 指针事件。已加隧道 `PointerPressed` 处理器，逻辑由 `ActivatePane` 单测覆盖。
- 1 万文件只测核心枚举，四区域同时加载的首屏和滚动帧率未测量。
- macOS TCC 保护目录首次访问需授权。
