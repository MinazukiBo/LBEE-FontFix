# Agent 检查与部署指南

适用于 Windows 10/11 x64、.NET Framework 4.8 和 Steam 正版 Little Busters! English Edition。目标是 Oya4me 的 v1.7.6 补全、Jack-Myth 的中文汉化和本项目的字库对齐修正。

## 复制给 Agent 的指令

> 请按 README-AGENT.md 核对工具和游戏目录，只运行 `--check`。报告目标路径、退出码和需要的操作，然后停止。不要安装补全、修正字库、启动游戏、结束游戏进程、改动存档或清空备份。

**默认只检查。** `--check` 不会下载补全、安装或改动游戏。`--deploy` 会重新检查并按当时的文件状态选择操作，没有强制“只修字库”的参数。只有用户明确授权了对应操作，且目标目录和安装状态未变时，才可在游戏退出后部署。

- **仅修字库（10）**。已装兼容的 v1.7.6 补全且资源校验通过。无需开新档。
- **首次安装补全（11）**。先确认是干净的 Steam 原版或已核实的 Jack-Myth 独立汉化。若只获准修字库，到此停止。安装前请用户另行备份存档，安装后按上游要求开新档。命令行部署不会移动或转换旧存档。

部署后再用 `--check` 验收，报告目标路径、退出码、备份位置和未完成项。

## 部署前检查

v1.0.1 的图形界面和命令行共用以下检查。任何状态下都会校验游戏主程序。命令行首次检查发现主程序或脚本不匹配时返回 21，报告文件名并停止。不要删除原文件、旧备份或绕过检查。

| 核对对象 | 使用的指纹 |
| --- | --- |
| Steam 主程序 LITBUS_WIN32.exe | SHA-256 047748C47AB636B5A97954688C9CB3D0EE68DE7960166EB427C4E00F6B3F172D |
| Steam 原版 SCRIPT.PAK | 18,368,940 字节，Steam 清单 SHA-1 93D8FB32703B6FEDA282EE410AC3E8B99933CAB6 |
| Jack-Myth 独立汉化 SCRIPT.PAK | SHA-256 4FA34B6FD48ECCBAC5398C0F258853A7111626EE8609EA330F95B915CB53BE43 |
| v1.7.6 补全 SCRIPT.PAK | SHA-256 96EAC18C730013299994CB88B35A3F6AD36633670A72AC2A4BDA8A99F81D7CFF |

只有前两种脚本可进入首次安装流程，还需通过字库、语音和备份检查。已安装补全的脚本会进入完整资源校验。Steam 原版脚本的指纹来自 depot 635941 的清单 2520951571952686434，仅用于识别游戏数据。安装器始终使用 SHA-256 校验。

## 检查或部署

从 [LBEE-FontFix v1.0.1](https://github.com/MinazukiBo/LBEE-FontFix/releases/download/v1.0.1/LBEE-FontFix.exe) 下载单文件程序，在包含 `LBEE-FontFix.exe` 的可写目录运行。工具不带 `--game` 时会自动查找 Steam 库。以下示例显式指定路径，以便核对同一目录下的游戏主程序和脚本。适用于 Windows PowerShell 5.1 和 PowerShell 7。

```powershell
$exe = (Resolve-Path -LiteralPath '.\LBEE-FontFix.exe').Path
if ((Get-FileHash -LiteralPath $exe -Algorithm SHA256).Hash -ne '96E368050311F43A0D34A14DFBC47E0B9D7E27726CAFA0243C344E5F3DA26ED5') { throw 'EXE 校验失败' }
$game = Join-Path ${env:ProgramFiles(x86)} 'Steam\steamapps\common\Little Busters! English Edition'
$deploy = $false
function Invoke-LBEEFontFix([string]$Mode) {
    $log = [IO.Path]::GetTempFileName()
    $p = Start-Process -FilePath $exe -ArgumentList "$Mode --game `"$game`"" -Wait -PassThru -WindowStyle Hidden -RedirectStandardOutput $log -ErrorAction Stop
    $lines = Get-Content -LiteralPath $log -Encoding UTF8
    $lines | ForEach-Object { Write-Host $_ }
    if ($p.ExitCode -eq 0 -and (@($lines)[-1] -ne '0 READY')) { throw "缺少成功标记，请检查 $log" }
    return $p.ExitCode
}
$code = Invoke-LBEEFontFix '--check'
if ($code -notin 0,10,11) { throw "检查失败，退出码 $code" }
if ($deploy -and $code -ne 0) {
    $code = Invoke-LBEEFontFix '--deploy'
    if ($code -ne 0) { throw "部署失败，退出码 $code" }
    if ((Invoke-LBEEFontFix '--check') -ne 0) { throw '部署后校验失败' }
}
```

- 将 `$game` 设为实际游戏根目录，路径末尾不加反斜杠。先保留 `$deploy = $false` 运行一次。核对退出码和授权范围后，才可改为 `$true` 再运行。
- 这是 Windows 图形程序。Agent 也可以直接传参数数组 `["--check", "--game", "<游戏根目录>"]` 启动 EXE，等待退出并捕获 UTF-8 标准输出。不要仅凭启动成功判断部署成功。
- 无参数启动会弹出图形向导。命令行模式不调用原图形向导。
- 首次安装补全需要 64 位 7-Zip 位于 `%ProgramFiles%\7-Zip\7z.exe`，并预留游戏盘 12 GiB 及下载目录约 1.03 GB。已安装补全时，检查和字库修正无需 7-Zip 或联网。不要把 Agent 超时设得短于下载与合并用时。
- 可提前把[原作者 v1.7.6 发布页](https://github.com/suixin0306-crypto/LBEE-Uncensored-Patch/releases/tag/v1.7.6)的 `LBEE_Uncensored_Patch_v1.7.6_setup.exe` 放在工具旁。程序会核对 SHA-256。下载中断后可重试，保留同目录的 `.lbee.part` 文件。代理不支持续传时会从头接收。不要替换成其他版本。

## 验收和异常

| 退出码 | 含义与处理 |
| --- | --- |
| 0 | 校验通过，最后一行应为 `0 READY`。已安装时重复部署只检查。 |
| 10 | `NEEDS_FONT` 表示补全资源完整，运行 `--deploy` 备份并安装字库修正，无需下载补全包。 |
| 11 | `NEEDS_SETUP` 表示需要安装 v1.7.6 补全和汉化，再修正字库。 |
| 20 | 参数、游戏目录或自动识别失败。核对唯一目录后指定 `--game`。 |
| 21 | 文件缺失、校验失败、游戏正在运行或存在旧备份冲突。先看错误文件名。 |
| 22 | 缺少 7-Zip 或游戏盘空间不足。 |
| 23 | 原版安装器下载或校验失败。检查网络、写入权限和原文件来源。 |
| 24 | 暂存、语音合并、文件替换或最终校验失败。保留日志和备份，检查回滚结果。 |

`0 READY` 表示游戏主程序和 12 个资源文件通过校验，包括剧情、语音、图片、字库和汉化 DLL。工具未测试游戏启动、游戏内显示、模组或存档兼容性。校验不匹配也可能表示版本差异，请勿自动强制覆盖。

首次部署会用已校验的原包提取资源和语音合并工具，在游戏目录内的独立暂存目录合并语音、修正字库并校验，再依次替换文件。变动前的文件保存在 `files\LBEE_ZH_H_backup` 和 `files\VOICE0.PAK.bak`。只修字库时备份为 `files\FONT.PAK.before-apply-*.bak`。替换出错时程序会尝试回滚，意外断电或强制终止时无法保证回滚。发现 `STAGING_REMAINS`、回滚错误或未知备份时请先报告，勿自行删除。

正常的 `--deploy` 不需要 Agent 操作浏览器、输入密码或更改系统执行策略。首次安装使用的工具和资源来自上游原包，详见[来源与说明](README.md#来源与致谢)。
