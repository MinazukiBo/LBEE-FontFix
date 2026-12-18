# Agent 检查、安装与撤销

此页只适用于[本分支源码构建的预览版](README.md#从源码构建)。Windows 10/11 x64、.NET Framework 4.8，目标为 Steam 正版 Little Busters! English Edition。

**不要向旧版传递预览版指令。** 仓库和 Releases 中的 `LBEE-FontFix.exe` 仍为 [v1.0.1](https://github.com/MinazukiBo/LBEE-FontFix/blob/v1.0.1/README-AGENT.md)，SHA-256 为 `96E368050311F43A0D34A14DFBC47E0B9D7E27726CAFA0243C344E5F3DA26ED5`。预览版输出文件名不同，不能用旧版摘要校验新构建。

## 可复制给 Agent 的只读指令

> 请核对预览版来源和 Steam 目录，只运行 `--check`。报告实际路径、识别出的版本、排版状态、可撤销记录、退出码及未能验证的项目，然后停止。不要安装、撤销、启动或终止游戏，不要改动存档或删除备份。

只有用户明确授权具体路线和目标后才执行对应的一条写入命令。授权仅限排版时，即使返回 11 也不得改装汉化。开始前请用户退出游戏。独立汉化和补全会修改脚本，旧存档可能不兼容，请用户提前另行备份并在安装后开新档。工具不读写存档，不代替用户处理旧档。

## 只读检查

在预览版所在目录运行。将 `$game` 替换为实际游戏根目录，末尾不加反斜杠。PowerShell 5.1 和 7 均可使用。图形程序须等待退出并捕获 UTF-8 标准输出。

```powershell
$exe = (Resolve-Path -LiteralPath '.\LBEE-FontFix-Preview.exe').Path
$game = 'D:\SteamLibrary\steamapps\common\Little Busters! English Edition'
function Invoke-LBEEPreview([string]$Action, [string]$Mode) {
    $log = [IO.Path]::GetTempFileName()
    $argsText = "--$Action --game `"$game`""
    if ($Mode) { $argsText += " --mode $Mode" }
    $p = Start-Process -FilePath $exe -ArgumentList $argsText -Wait -PassThru -RedirectStandardOutput $log -ErrorAction Stop
    Get-Content -LiteralPath $log -Encoding UTF8 | ForEach-Object { Write-Host $_ }
    return $p.ExitCode
}
$code = Invoke-LBEEPreview check
```

`--check` 可省略 `--game` 以自动定位唯一的 Steam 目录。安装和撤销必须显式指定 `--game` 和 `--mode`。预览版不会为不带模式的旧 `--deploy` 自动选择任何安装路线。

| 明确授权的操作 | 安装命令 | 对应撤销命令 |
| --- | --- | --- |
| Steam 原版安装独立汉化并修正排版 | `Invoke-LBEEPreview deploy jack` | `Invoke-LBEEPreview undo jack` |
| 原版或受支持的独立汉化安装补全包并修正排版 | `Invoke-LBEEPreview deploy full` | `Invoke-LBEEPreview undo full` |
| 已有受支持汉化，仅修正排版 | `Invoke-LBEEPreview deploy font` | `Invoke-LBEEPreview undo font` |

直接启动时传参数数组，例如 `["--deploy", "--mode", "font", "--game", "<游戏根目录>"]`。`jack` 会启动已核验的 Jack-Myth 程序处理副本，**需要用户在控制台按键并关闭完成提示**，不适用于无人值守。若弹出选择游戏路径的对话框应取消。`full` 不运行补全安装向导，仅在暂存副本上运行已核验的语音合并工具。`font` 和全部撤销不调用上游程序，不联网。

## 识别与验收

| 输出或退出码 | 如何判断 |
| --- | --- |
| `STATE Steam / Jack / Full` | 原版、独立汉化或补全包。`ALIGNED` 表示目标字库已就绪，`UNALIGNED` 表示尚未修正 |
| `UNDO jack / full / font` | 本次检查可选的撤销模式。没有相应记录就不能撤销该操作 |
| 0 | 检查或安装成功的末行为 `0 READY`，撤销成功为 `0 RESTORED` |
| 10 | `--check` 识别到已支持的汉化，可选择仅修排版 |
| 11 | `--check` 识别到 Steam 原版，需用户选择汉化路线 |
| 20 | 参数或目录有误，或旧命令未指定模式 |
| 21 | 未通过文件、清单或路线检查，查看错误文件名和具体原因 |
| 24 | 下载、上游程序、备份、写入、回滚或撤销验证出错。保留备份和日志，检查错误说明 |

写入后重新运行 `--check`。独立汉化应为 `Jack ALIGNED`，补全包应为 `Full ALIGNED`，仅排版不改变汉化种类。撤销后对照操作前记录，回到原版时检查返回 11，回到未修正的汉化时返回 10，回到已修正的汉化时返回 0。不要只凭进程启动或单独一个退出码断言成功。报告目标、操作、前后状态、退出码、`HISTORY` 路径及未完成项。

## 文件校验和恢复边界

- `Resources.cs` 检查主程序和 12 个资源位置。Steam 原版要求不存在 `dsound.dll`，主程序、语音和字库使用已知 SHA-256，原版脚本和图片采用 Steam depot 635941 清单 2520951571952686434 的文件 SHA-1 识别。清单指纹只用于识别原版数据。上游下载和本地备份一律用 SHA-256。
- 独立汉化要求已知 Jack-Myth 剧情、DLL、字库和六个图片包，并保留原版 `VOICE0.PAK`、`EVENTCG.PAK` 和 `SYSCG2.PAK`。补全包要求 v1.7.6 的资源。两条路线接受已知的两种 `OTHCG.PAK`。其他输出、重解析点或资源不匹配均停止。文件校验不等于游戏能启动或存档兼容。
- 每次写入使用独立暂存目录，按固定文件清单保存操作前的副本，以 SHA-256 复核。`.lbee-history\stack.dat` 使用当前用户的 Windows DPAPI 和游戏路径保护，记录各层操作前后的指纹。请保留整个目录，勿从其他电脑或游戏目录复制记录。仅排版不备份或替换其他游戏资源。
- 整次安装支持单独撤销随附排版。后续另行执行的 `font` 操作须先撤销，不能越过新记录恢复旧安装。对外部已有汉化，只能撤销工具在其上做过的操作。旧版备份和第三方文件不能充当本版清单。
- 替换前后复核文件。失败时尝试按相反顺序回滚，不覆盖中途变动的文件。断电、强制退出或外部并发修改可能导致无法完整回滚。若有 `pending`、清单异常或回滚错误，请保留 `.lbee-stage-*`、`.lbee-history` 和原文件，先报告并人工核查，勿自行删除、移动或绕过检查。

[下载来源、空间要求与构建测试](README.md)
