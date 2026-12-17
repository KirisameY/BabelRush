# DSH 环境专属排障手册

> ⚠️ **适用范围**：本手册**仅适用于 DSH（DeepSeek Harness）客户端及受限沙箱环境**。
> 在普通本机终端、或 Antigravity 等支持自动审批绕过沙箱执行构建的环境里，**不需要执行或参考本手册中的绕行方案**（直接按 [WORKFLOW.md](WORKFLOW.md) 构建即可）。

---

## 一、并行 MSBuild 静默失败

**症状**：`dotnet build` 输出：

```text
生成失败。
    0 个警告
    0 个错误
```

退出码为 `1`，无任何 `error` 行；即使加 `-v diag` 也无法定位具体报错。

**根因**：DSH 环境下的并行 MSBuild 节点通信存在问题，与项目代码无关。

**对策**：所有 `dotnet build` 命令始终显式加上 `-m:1`：

```powershell
dotnet build .\BabelRushR.sln -m:1
```

---

## 二、DSH Windows `workspace-write` 子目录 `Access is denied`

### 1. 症状识别与误判排查

- **症状 A（全盘失败）**：连 `pwd` 等命令都报 `SetNamedSecurityInfoW failed (Win32 5): grantWrite(<工作区>)`，说明工作区根目录的授权物化失败。
- **症状 B（根目录可写、子目录全拒）**：向工作区根目录写入正常，向任何已有子目录写入均报 `UnauthorizedAccessException` / `Access to the path '…' is denied`。
- **易误判对照**：DSH 自带的文件读写工具走宿主进程（正常用户身份），因此「文件工具能写」不能证明 shell 权限正常。

### 2. 根因原理

DSH 的受限 shell 运行在 **Low 完整性级别（Low IL，`S-1-16-4096`）** + 按工作区派生的合成身份 `S-1-4-<哈希>`，且令牌中摘除了 `Authenticated Users` 等常规组。低完整性进程写入文件必须同时满足两道关：

1. **DACL**：存在允许该 `S-1-4-…` 身份写入的 ACE；
2. **SACL 完整性标签**：目标对象的完整性标签为 **Low**（Windows 强制完整性控制阻止 Low 进程向 Medium/High 对象写入，即 no-write-up）。

DSH 只会把 `S-1-4-…` 和 Low 标签设置到**工作区根目录**，而 Windows **不会把可继承 ACE 与完整性标签追溯下发到已存在的子项**。在非系统盘（如 `D:\`）上，目录通常只有 `Authenticated Users:(I)(M)`、没有给当前账号显式授予 `WRITE_OWNER`，导致修改 SACL 完整性标签时返回 `Win32 5`。因为目录所有者隐式拥有 `WRITE_DAC`，**无需管理员权限**即可先给自己补齐 `WO`（`WRITE_OWNER`），再整树设回 Low 标签并触发 DACL 继承重算。

> ⚠️ **前置条件**：工作区根目录必须已被 DSH provision 过（已带有 `S-1-4-…` ACE）。`icacls` 无法直接给合成 SID 添加 ACE（会报 `No mapping between account names and security IDs`），只能靠对已有对象重写描述符从根目录继承下来。

### 3. 修复与验证

先切换到**「完全权限」档位**执行（Low 完整性 shell 改不动 Medium 对象）：

```powershell
$root = 'D:\Documents\project\Games\BabelRushRecast'
$me   = "$env:USERDOMAIN\$env:USERNAME"

# 1) 全树补「取所有权」(WO)，没有这一步第 2 步会报 Access is denied (5)
icacls $root /grant "${me}:(OI)(CI)(M,WO)" /T /C /Q

# 2) 全树设置 Low 完整性标签，同时促使已存在子项重新计算继承的 S-1-4- ACE
icacls $root /setintegritylevel "(OI)(CI)Low" /T /C /Q
```

完成后切回**「工作区可写」档位**做三层验证（不可在完全权限下验证）：

```powershell
# 1) 根目录与子目录均有 Low Mandatory Level
icacls $root | Select-String 'Mandatory'
icacls "$root\BabelRushR.Core" | Select-String 'Mandatory'

# 2) 子目录继承到了 S-1-4- ACE
icacls "$root\BabelRushR.Core" | Select-String 'S-1-4-'

# 3) 在子目录实际写入测试
Set-Content "$root\BabelRushR.Core\__probe.tmp" 'x'
Remove-Item "$root\BabelRushR.Core\__probe.tmp"
```

### 4. 常见踩坑与安全权衡

- **不要用 PowerShell `Set-Acl` 写标签**：缺 `WRITE_OWNER` 时 `Set-Acl` 会静默成功但标签根本未落盘；唯一判据是 `icacls` 末尾出现 `Mandatory Label`。
- **必须带 `/T`**：若父目录本身已经是 Low，再对其不带 `/T` 执行 `/setintegritylevel` 不会触发向子项传播。
- **不要用 `/reset` 当成已修好**：`icacls <子目录> /reset` 会让 `S-1-4-…` 继承项显现，但标签依然缺失。
- **新搬入/新克隆文件**：不会自动变成 Low；若 DSH 重新 provision 或新放入外部大目录，需要重跑上述两条命令。
- **安全权衡与撤回**：整棵工作区（含 `.git`）变为 Low 完整性后，任何 Low 完整性进程都能修改其中文件（正常用户账号不受影响）。如需撤回：

```powershell
icacls $root /setintegritylevel "(OI)(CI)Medium" /T /C /Q
# 如需同时撤回显式授权（注意 /remove:g 会移除该账号全部显式授予项，先用 icacls 检查）
icacls $root /remove:g "$me" /T /C /Q
```

- **上游参考**：[deepseek-harness Discussion #8339](https://github.com/deepseek-ai/deepseek-harness/discussions/8339)（上游只覆盖根目录及新建子目录；本仓库因需覆盖既有文件故使用 `/T`）。
- **替代方案**：切换会话至「完全权限」，或将仓库放在 `C:\Users\<你>\` 下（通常默认对当前账号授予完全控制 `(F)`）。

### 5. 附：可复用修复脚本（`fix-dsh-workspace.ps1`）

必须在**「完全权限」档位**下运行：

```powershell
param(
    [Parameter(Mandatory)] [string] $Workspace,
    [switch] $WhatIf
)

$root = (Resolve-Path -LiteralPath $Workspace).Path
$me   = "$env:USERDOMAIN\$env:USERNAME"

if (-not (Test-Path -LiteralPath $root -PathType Container)) {
    throw "不是有效目录: $root"
}

Write-Host "工作区: $root"
Write-Host "账号  : $me"

$before = icacls $root | Select-String 'Mandatory'
Write-Host "当前标签: $(if ($before) { $before.Line.Trim() } else { '无' })"

if ($WhatIf) {
    Write-Host "`n[WhatIf] 将执行:"
    Write-Host "  icacls `"$root`" /grant `"${me}:(OI)(CI)(M,WO)`" /T /C /Q"
    Write-Host "  icacls `"$root`" /setintegritylevel `"(OI)(CI)Low`" /T /C /Q"
    return
}

icacls $root /grant "${me}:(OI)(CI)(M,WO)" /T /C /Q
if ($LASTEXITCODE -ne 0) { throw "补 WRITE_OWNER 失败 (exit $LASTEXITCODE)" }

icacls $root /setintegritylevel "(OI)(CI)Low" /T /C /Q
if ($LASTEXITCODE -ne 0) { throw "设标签失败 (exit $LASTEXITCODE)" }

$after = icacls $root | Select-String 'Mandatory'
Write-Host "`n完成。当前标签: $(if ($after) { $after.Line.Trim() } else { '无 —— 没生效！' })"
Write-Host "`n下一步：切回「工作区可写」，然后在一个子目录里做写入测试。"
```

---

## 三、.NET SDK 11 具名管道、`DOTNET_CLI_HOME` 与离线还原

### 1. SDK 11 具名管道拦截（`MSB3883`）

**症状**：在 `Csc` 任务报：

```text
error MSB3883: 意外的异常:
error : Access to the path '\\.\pipe\LOCAL\dotnet_<guid>' is denied.
```

`-p:UseSharedCompilation=false`、`DOTNET_CLI_USE_MSBUILD_SERVER=0`、`-nodeReuse:false` 均无法绕过。

**根因**：`.NET SDK 11.0.100` 的 MSBuild / `Csc` 会使用具名管道通信，而 DSH 的 `workspace-write` 与 `read-only` 沙箱均封锁了具名管道，仅 `danger-full-access` 放行；`.NET SDK 10.0.100` 不受此影响。

**对策**：保持仓库根 [global.json](../global.json) 钉住 `10.0.100`（先用 `dotnet --version` 确认输出 `10.0.100` 再构建），或直接切到完整权限构建。

### 2. `DOTNET_CLI_HOME` 与 NuGet 离线还原

- 若 `dotnet` 首次运行试图向 `C:\Users\<你>\.dotnet\*.sentinel` 写入被拒，在受限 shell 中临时设置：
  - `DOTNET_CLI_HOME=<workspace>\.tmp\dotnet-home`
  - `NUGET_PACKAGES=%USERPROFILE%\.nuget\packages`
- 若 DSH 沙箱内无网络或 nuget.org 不可达，在有本地缓存的前提下可用空源离线还原或直接加 `--no-restore`：

```powershell
dotnet restore .\BabelRushR.Core.Test\BabelRushR.Core.Test.csproj --source .\.tmp\empty-feed -p:NuGetAudit=false
```

### 3. 区分不同的 `Access denied` 报错

| 错误里的路径 | 性质 | 处理 |
| --- | --- | --- |
| 工作区内普通子目录路径 | 沙箱完整性标签或继承 ACE 缺失 | 按第二节重跑两条 `icacls` |
| `C:\Users\<你>\.dotnet\*.sentinel` | 工作区外 CLI home 写入被拒 | 设置 `DOTNET_CLI_HOME` 到工作区内 |
| `\\.\pipe\LOCAL\dotnet_<guid>` | SDK 11 具名管道被封 | 确认 `global.json` 钉住 `10.0.100` 或切完整权限（`icacls` 无效） |
| `AppData\Roaming\NuGet\NuGet.Config` / `GodotNuGetFallbackFolder` | 读取工作区外用户配置被拒 | 切完整权限或按沙箱配置放行 |

---

## 四、DSH 下 `dotnet test` / testhost 限制

除项目本身使用 `xunit.v3`（MTP）外，在 DSH 沙箱里即便退回 VSTest，`testhost` 启动时调用 `OpenProcess` 获取父进程句柄也会被沙箱拒绝（`Win32Exception (5)`）。因此永远直接运行构建产物 `*.Test.exe`，无需为此申请 `danger-full-access`。

---

## 五、DSH 客户端 Markdown 文件链接反斜杠陷阱

在 DSH 客户端对话回复中，链接目标**禁止出现反斜杠**（一律使用正斜杠或相对路径）：

```markdown
❌ [WORKFLOW.md](D:\Documents\project\Games\BabelRushRecast\.agent\WORKFLOW.md)
✅ [WORKFLOW.md](D:/Documents/project/Games/BabelRushRecast/.agent/WORKFLOW.md)
✅ [WORKFLOW.md](.agent/WORKFLOW.md)
```

原因：DSH 的 Markdown 解析器会把 `\.`（以及 `\*`、`\_`、`\[` 等）当作转义字符吃掉反斜杠，导致 `.agent` 前的路径分隔符消失而无法点击。代码块内的命令示例与结构化文件卡片不受此影响。
