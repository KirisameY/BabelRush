# 工作流与验证

> 💡 若当前运行环境为 **DSH（DeepSeek Harness）** 受限沙箱，构建和工具链行为会有额外限制，请另行阅读 [DSH-ENV.md](DSH-ENV.md)。在普通本机或 Antigravity 等支持自动审批绕过沙箱的环境下，按本文执行即可。

---

## 环境基线

| 项 | 值 |
| --- | --- |
| `.NET SDK` | `10.0.100`（由仓库根 [global.json](../global.json) 钉住） |
| Godot | `4.7.2`（`Godot.NET.Sdk/4.7.2`，[project.godot](../BabelRush/project.godot) 声明 `4.7 / C# / Mobile`） |
| 控制台输出 | Windows 中文环境下 SDK 消息为中文或受控制台编码影响出现局部乱码，属正常现象 |

---

## 标准构建与测试流程

### 1. 构建解决方案

```powershell
dotnet build .\BabelRushR.sln
```

> **沙箱提示（Antigravity 等环境）**：构建会读取用户目录 `%APPDATA%\NuGet\NuGet.Config` 以及 `%APPDATA%\Godot\mono\GodotNuGetFallbackFolder`。若在受限沙箱中执行报错，直接绕过沙箱（如 Antigravity 下设置 `BypassSandbox: true`）执行 `dotnet build` 即可；当前环境支持自动审批，无需做离线绕行或切临时目录。
>
> 若所有项目的还原缓存均未变化，可加 `--no-restore` 加速增量构建；但新增包或切机后首次构建请去掉 `--no-restore`。

### 2. 运行测试（直接跑 exe，不要用 `dotnet test`）

两个测试项目均基于 **`xunit.v3` 4.0.2 + Microsoft.Testing.Platform（MTP）**，构建产物本身就是独立可执行文件：

```powershell
# Core 测试（可直接沙箱内运行）
& .\BabelRushR.Core.Test\bin\Debug\net10.0\BabelRushR.Core.Test.exe -noColor

# Mvvm 测试（可直接沙箱内运行）
& .\BabelRushR.Mvvm.Test\bin\Debug\net10.0\BabelRushR.Mvvm.Test.exe -noColor
```

**为什么不用 `dotnet test`**：仓库未在 `global.json` 中配置 `dotnet.test` 的 MTP runner，执行 `dotnet test` 会直接触发 `Microsoft.Testing.Platform.MSBuild.targets` 报错：`Testing with VSTest target is no longer supported by Microsoft.Testing.Platform on .NET 10 SDK and later`。直接执行对应 `.exe` 即可。

### 3. 验收标准

- `dotnet build .\BabelRushR.sln`：`0 个错误`（目前 `BabelRushR.Core` 有 10 条既有 `CS8604` 警告，`RegistryCreateUtils.CreateFallback` 传入 `ILogger` 处）。
- `BabelRushR.Core.Test.exe`：`Failed: 0`（当前基线见 [README.md](README.md)）。
- `BabelRushR.Mvvm.Test.exe`：`Failed: 0`（当前基线见 [README.md](README.md)）。
- 若改动涉及 `BabelRush` 工程，确认产出 `BabelRush/.godot/mono/temp/bin/Debug/BabelRushR.dll`。

---

## Godot 实机启动

当改动涉及表现层（`BabelRush/`）、手牌交互或内容包实机加载时，直接启动 Godot 对应测试场景（若需连接桌面窗口或图形驱动，绕过沙箱启动）：

```powershell
# 游戏主入口（Main.tscn，经 BabelRushSceneTree 自动完成内容包加载）
& 'C:\Godot 4\4.7\Godot_v4.7.2-stable_mono_win64.exe' --path .\BabelRush

# 游戏主测试场景
& 'C:\Godot 4\4.7\Godot_v4.7.2-stable_mono_win64.exe' --path .\BabelRush res://Test/TestGamePlay.tscn

# 卡牌试验场景
& 'C:\Godot 4\4.7\Godot_v4.7.2-stable_mono_win64.exe' --path .\BabelRush res://Test/TestCard.tscn
```

> 新增或重命名标注 `[GlobalClass]` 的 C# 脚本（如 `BabelRushSceneTree`）后，须先编译方案再执行一次无头导入刷新 `.godot/global_script_class_cache.cfg`（或用编辑器打开项目），否则 Godot 启动时会提示找不到类型：
>
> ```powershell
> & 'C:\Godot 4\4.7\Godot_v4.7.2-stable_mono_win64_console.exe' --headless --import --path .\BabelRush
> ```

---

## 通用故障速查

| 现象 | 原因 | 处理 |
| --- | --- | --- |
| `Testing with VSTest target is no longer supported` | 对 MTP 测试项目执行了 `dotnet test` | 改用上方命令直接执行 `*.Test.exe` |
| `MSB1009: 项目文件不存在` | Godot 目录叫 `BabelRush`，但工程文件叫 `BabelRushR.csproj` | 使用 `BabelRush\BabelRushR.csproj` |
| `未能读取 NuGet.Config` / 找不到 `GodotNuGetFallbackFolder` | 在默认文件沙箱中无法读取 `%APPDATA%` | 绕过沙箱执行 `dotnet build`（若当前为 DSH 环境，见 [DSH-ENV.md](DSH-ENV.md)） |
| `NETSDK1064: 未找到版本为 ... 的包` | `--no-restore` 模式下本地包资产不完整 | 去掉 `--no-restore`，执行一次完整 `dotnet build .\BabelRushR.sln` |
| `NU1900 … api.nuget.org` | 联网检查安全漏洞超时 | 忽略，不影响本地构建 |
| `MSB4276 … WorkloadAutoImportPropsLocator` | SDK 探测噪音 | 忽略 |
| 控制台输出中文乱码 | 终端代码页差异 | 无害 |
| DSH 沙箱下的并行构建静默失败 / 具名管道 / 子目录 ACL 拒绝 | 仅限 DSH 受限沙箱的问题 | 见 [DSH-ENV.md](DSH-ENV.md) |

---

## Git 约定

- 分支：`master`（单分支工作流）。
- 提交信息：**中文**，简明说明改动范围与内容（例如 `優化VM/View多態的實現`、`測試跟進`）。
- **阶段收尾**：分阶段任务须在**每个阶段**完成并通过验证后，分别按 [MAINTENANCE.md](MAINTENANCE.md) 同步更新对应 `.agent/` 文档并各自提交一次 git commit，不要攒到最后合并提交，也不要跳过提交步骤（不要自行 push）。
- **不要自行 push**（除非用户明确要求）。工作区里 [WorkPlan.md](../WorkPlan.md) 常带有作者自己的未提交进度标记，不要当成脏数据回滚或清理。
