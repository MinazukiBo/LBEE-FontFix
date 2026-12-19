# Agent 检查、安装与撤销

本文适用于 [v1.1.3 正式版](https://github.com/MinazukiBo/LBEE-FontFix/releases/tag/v1.1.3) 及[对应源码构建](docs/BUILD.md)。请先核对 README 中的版本与摘要。目标为 Windows x64 上的 Steam 正版 Little Busters! English Edition。单文件程序自带运行环境，首次运行会解压到临时目录。安装包和续传记录放在用户启动的 EXE 旁。

`jack` 固定安装 Jack-Myth 2026.10.1，`full` 固定安装 Oya4me v1.7.6。Jack-Myth 2026.12.19 已在生成字库时修正字体浮动，超出本工具支持范围。发现未识别的脚本或字库时停止，不要强行套用旧表。仅凭校验失败无法判断具体版本。

**请勿向旧版传递 v1.1.3 的指令。** v1.0.0 和 v1.0.1 都使用过文件名 `LBEE-FontFix.exe`，不能仅凭文件名判断版本。请从本版发布页获取 `LBEE-FontFix-v1.1.3.exe`，并核对[对应版本的 SHA-256](docs/BUILD.md)。

## 可复制给 Agent 的只读指令

> 请核对 v1.1.3 的来源和 Steam 目录，只运行 `--check`。报告实际路径、识别出的版本、排版状态、可撤销记录、退出码及未能验证的项目，然后停止。不要安装、撤销、启动或终止游戏，不要改动存档或删除备份。

只有用户明确授权具体路线和目标后才执行对应的一条写入命令。授权仅限排版时，即使返回 11 也不得改装汉化。开始前请用户退出游戏。

仅修正或撤销排版只更换字库。安装独立汉化或补全包会更换剧情脚本，旧存档可能无法读取，建议安装后开新档。撤销汉化会恢复安装前的剧情脚本，安装后新建或覆盖的存档可能无法读取。安装或撤销汉化前请提醒用户自行备份存档。工具不读写、备份或转换存档，不能根据游戏文件检查结果推断读档兼容性。

## 只读检查

在程序所在目录运行。将 `$game` 替换为实际游戏根目录，末尾不加反斜杠。PowerShell 5.1 和 7 均可使用。图形程序须等待退出并捕获 UTF-8 标准输出。

```powershell
$exe = (Resolve-Path -LiteralPath '.\LBEE-FontFix-v1.1.3.exe').Path
$game = 'D:\LBEE 测试副本'
function Invoke-LBEEFontFix([string]$Action, [string]$Mode) {
    $log = [IO.Path]::GetTempFileName()
    $argsText = "--$Action --game `"$game`""
    if ($Mode) { $argsText += " --mode $Mode" }
    $options = @{ FilePath=$exe; ArgumentList=$argsText; Wait=$true; PassThru=$true
                  RedirectStandardOutput=$log; ErrorAction='Stop' }
    if ($Action -ne 'deploy' -or $Mode -ne 'jack') { $options.WindowStyle = 'Hidden' }
    try {
        $p = Start-Process @options
        Get-Content -LiteralPath $log -Encoding UTF8 | ForEach-Object { Write-Host $_ }
        return $p.ExitCode
    } finally {
        Remove-Item -LiteralPath $log -ErrorAction SilentlyContinue
    }
}
$code = Invoke-LBEEFontFix check
```

`--check` 可省略 `--game` 以自动定位唯一的 Steam 目录。验收副本时始终显式传入副本路径。`--ui --game "D:\LBEE 测试副本"` 打开指定目录的图形界面，只在用户确认后写入。安装和撤销的命令行模式必须显式指定 `--game` 和 `--mode`，无模式的 `--deploy` 不会自动选择安装路线。

| 明确授权的操作 | 安装命令 | 对应撤销命令 |
| --- | --- | --- |
| Steam 原版安装独立汉化并修正排版 | `Invoke-LBEEFontFix deploy jack` | `Invoke-LBEEFontFix undo jack` |
| 原版或受支持的独立汉化安装补全包并修正排版 | `Invoke-LBEEFontFix deploy full` | `Invoke-LBEEFontFix undo full` |
| 已有受支持汉化，仅修正排版 | `Invoke-LBEEFontFix deploy font` | `Invoke-LBEEFontFix undo font` |

直接启动时传参数数组，例如 `["--deploy", "--mode", "font", "--game", "<游戏根目录>"]`。`jack` 会启动已核验的 Jack-Myth 程序处理副本，**需要用户在控制台按键并关闭完成提示**，不适用于无人值守。若弹出选择游戏路径的对话框应取消。`full` 不运行补全安装向导，仅在暂存副本上运行已核验的语音合并工具。`font` 和全部撤销不调用上游程序，不联网。

## 识别与验收

| 输出或退出码 | 如何判断 |
| --- | --- |
| `STATE Steam / Jack / Full` | 原版、独立汉化或补全包。`ALIGNED` 表示目标字库已就绪，`UNALIGNED` 表示尚未修正 |
| `UNDO jack / full / font` | 本次检查可选的撤销模式。没有相应记录就不能撤销该操作 |
| `DOWNLOAD …` | 正在连接、准备续传或核对完整缓存。字节数表示本地已有进度，服务器可能改为返回完整文件 |
| `NOTICE …` | 操作提示。工具不会等待用户确认或自动备份存档，请在执行命令前告知风险 |
| 0 | 检查或安装成功的末行为 `0 READY`，撤销成功为 `0 RESTORED` |
| 10 | `--check` 识别到已支持的汉化，可选择仅修排版 |
| 11 | `--check` 识别到 Steam 原版，需用户选择汉化路线 |
| 20 | 参数或目录有误，或旧命令未指定模式 |
| 21 | 未通过文件、清单或路线检查，查看错误文件名和具体原因 |
| 24 | 下载、上游程序、备份、写入、回滚或撤销验证出错。保留备份和日志，检查错误说明 |

写入命令输出的 `STATE` 反映写入前的状态。仅 `--check` 列出通过当前检查的撤销选项。若上一层备份异常，程序会输出 `WARNING` 并隐藏整层撤销。单独撤销随附排版不弹出整层记录，因此可能仍可用。

v1.1.3 先在暂存目录写完并校验操作标记，再将其移入撤销目录。成功撤销或成功回滚后，只清理本次已失效的备份，核对文件内容和恢复结果后再删除。单独撤销随附排版时仍保留整层撤销所需的备份。旧版遗留目录不会自动清扫。暂存目录或备份清理失败时请报告所有 `WARNING` 和路径，保留文件。清理警告与操作结果分别报告，请同时核对退出码。

用本版撤销到空清单且没有待处理标记后，空清单仅绑定原 Windows 用户。可在同一账号下移动游戏目录，移动后使用 v1.1.3 检查。非空清单、待处理标记和旧版写出的空清单仍绑定原路径。旧版程序无法读取本版新写出的空清单。

提交成功后若操作标记暂时无法清理，程序会输出 `WARNING` 并返回 0。请报告警告和检查结果，勿重复安装。只读检查不会删除标记。下一次已获授权的写入会重新校验清单、资源、当前层备份和标记，匹配后才尝试清理。旧版、损坏或不匹配的标记仍会拦截操作。返回 24 时不要假定文件未改变或自动重试。

若明确提示下载中断，请记录原错误和已保存的字节数。重试同一安装路线时，工具会自动检查进度，无需额外参数。完整本地原包优先，其次为工具旁的 `.lbee.resume`，最后才会尝试旧版 `.lbee.part`。本版用 Windows DPAPI 保护进度摘要，并绑定用户、文件位置、安装包哈希和大小。新记录会先写入临时文件、刷新并校验，再替换原有记录。旧版缓存只读。缓存校验失败时保留文件并报告路径。不要把进度文件当作安装包，也不要改动 `.lbee-history` 来处理下载问题。

写入后重新运行 `--check`。独立汉化应为 `Jack ALIGNED`，补全包应为 `Full ALIGNED`，仅排版不改变汉化种类。撤销后对照操作前记录，回到原版时检查返回 11，回到未修正的汉化时返回 10，回到已修正的汉化时返回 0。不要只凭进程启动或单独一个退出码断言成功。报告目标、操作、前后状态、退出码、`HISTORY` 路径及未完成项。

## 文件校验和恢复边界

- 区分补丁大小和安装时的可用空间。补全包约 1.03 GB，安装时还要暂存、合并语音并备份部分游戏本体文件。只报告本次安装方式对应的游戏盘剩余空间要求，见 [补丁大小和安装空间](README.md#补丁大小和安装空间)。游戏已经占用的空间不计入剩余空间。
- `Resources.cs` 检查主程序和 12 个资源位置。Steam 原版要求不存在 `dsound.dll`，主程序、语音和字库使用已知 SHA-256，原版脚本和图片采用 Steam depot 635941 清单 2520951571952686434 的文件 SHA-1 识别。清单指纹只用于识别原版数据。上游下载和本地备份一律用 SHA-256。
- 独立汉化要求已知 Jack-Myth 剧情、DLL、字库和六个图片包，并保留原版 `VOICE0.PAK`、`EVENTCG.PAK` 和 `SYSCG2.PAK`。补全包要求 v1.7.6 的资源。两条路线接受已知的两种 `OTHCG.PAK`。其他输出、重解析点或资源不匹配均停止。文件校验不等于游戏能启动或存档兼容。
- 每次写入使用独立暂存目录，按固定文件清单保存操作前的副本，以 SHA-256 复核。`.lbee-history\stack.dat` 有记录时使用当前用户的 Windows DPAPI 和游戏路径保护，记录各层操作前后的指纹。请保留整个目录，勿从其他电脑或游戏目录复制记录。仅排版不备份或替换其他游戏资源。
- 整次安装支持单独撤销随附排版。后续另行执行的 `font` 操作须先撤销，不能越过新记录恢复旧安装。对外部已有汉化，只能撤销工具在其上做过的操作。旧版备份和第三方文件不能充当本版清单。
- 替换前后复核文件。失败时尝试按相反顺序回滚，不覆盖中途变动的文件。断电、强制退出或外部并发修改可能导致无法完整回滚。若无法确认 `pending` 的提交状态，或出现清单异常、回滚错误，请保留 `.lbee-stage-*`、`.lbee-history` 和原文件，先报告并人工核查，勿自行删除、移动或绕过检查。

[安装与空间要求](README.md) · [源码构建与文件摘要](docs/BUILD.md)
