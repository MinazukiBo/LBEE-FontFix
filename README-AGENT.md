# Agent 一键部署指南

适用于 Windows 10/11 x64、.NET Framework 4.8 和 Steam 正版 Little Busters! English Edition。目标是 Oya4me 的 v1.7.6 补全、Jack-Myth 的中文汉化和本项目的字库对齐修正。

## 复制给 Agent 的指令

> 请按 README-AGENT.md 部署 LBEE-FontFix。核对工具和游戏主程序，先运行 --check。若资源已就绪则结束。若需要安装补全，先确认当前游戏为干净的 Steam 版或已核实的独立汉化，不要把未知模组当成原版。运行 --deploy 后再用 --check 验收。报告目标路径、退出码、备份位置和未完成项。不要启动游戏、结束游戏进程、改动存档或清空备份。

只检查时使用 `--check`，不会下载、安装或改动游戏。只有用户要求安装时才使用 `--deploy`。部署前退出游戏。首次安装补全前请另行备份重要存档。命令行模式保留现有存档，不会移动或转换存档。上游要求补全后开新档，仅修字库无需重开。

## 部署前检查

先用下方脚本的默认模式检查。v1.0.0 的 `0 READY` 只覆盖补全资源和字库，建议额外核对游戏主程序。已测试的 Steam 主程序 `LITBUS_WIN32.exe` 的 SHA-256 为 `047748C47AB636B5A97954688C9CB3D0EE68DE7960166EB427C4E00F6B3F172D`。如不匹配，请报告版本差异。

`11 NEEDS_SETUP` 表示尚未确认安装补全。v1.0.0 在此分支没有验证原剧情脚本是否属于其他模组。已测试的 Jack-Myth 独立汉化 `files\SCRIPT.PAK` 的 SHA-256 为 `4FA34B6FD48ECCBAC5398C0F258853A7111626EE8609EA330F95B915CB53BE43`。这个值只用于识别该汉化。遇到来源不明的脚本时先报告，避免自动覆盖。

## 检查或部署

从 [LBEE-FontFix v1.0.0](https://github.com/MinazukiBo/LBEE-FontFix/releases/download/v1.0.0/LBEE-FontFix.exe) 下载单文件程序，在包含 `LBEE-FontFix.exe` 的可写目录运行。工具不带 `--game` 时会自动查找 Steam 库。以下示例显式指定路径，以便核对同一目录下的游戏主程序和脚本。适用于 Windows PowerShell 5.1 和 PowerShell 7。

```powershell
$exe = (Resolve-Path -LiteralPath '.\LBEE-FontFix.exe').Path
if ((Get-FileHash -LiteralPath $exe -Algorithm SHA256).Hash -ne '4C453AEEA3257977848B8FB0292F3B8D3BC5A36FA41AB6C95620D32914A6792B') { throw 'EXE 校验失败' }
$game = Join-Path ${env:ProgramFiles(x86)} 'Steam\steamapps\common\Little Busters! English Edition'
$deploy = $false
$confirmedSteam = $false
$main = Get-FileHash -LiteralPath (Join-Path $game 'LITBUS_WIN32.exe') -ErrorAction Stop
if ($main.Hash -ne '047748C47AB636B5A97954688C9CB3D0EE68DE7960166EB427C4E00F6B3F172D') { throw '请核对游戏主程序版本' }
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
    if ($code -eq 11 -and !$confirmedSteam) {
        $scriptHash = (Get-FileHash -LiteralPath (Join-Path $game 'files\SCRIPT.PAK') -ErrorAction Stop).Hash
        if ($scriptHash -ne '4FA34B6FD48ECCBAC5398C0F258853A7111626EE8609EA330F95B915CB53BE43') { throw '请确认是否为干净的 Steam 安装，或核对已有模组' }
    }
    $code = Invoke-LBEEFontFix '--deploy'
    if ($code -ne 0) { throw "部署失败，退出码 $code" }
    if ((Invoke-LBEEFontFix '--check') -ne 0) { throw '部署后校验失败' }
}
```

- 将 `$game` 设为实际游戏根目录，路径末尾不加反斜杠。用户要求安装时，把 `$deploy` 改为 `$true`。只有独立确认是未安装其他模组的 Steam 原版时，才将 `$confirmedSteam` 改为 `$true`。已识别的独立汉化不需要此选项。
- 这是 Windows 图形程序。Agent 也可以直接传参数数组 `["--deploy", "--game", "<游戏根目录>"]` 启动 EXE，等待退出并捕获 UTF-8 标准输出。不要仅凭启动成功判断部署成功。
- 无参数启动会弹出图形向导。命令行模式不调用原图形向导。
- 首次安装补全需要 64 位 7-Zip 位于 `%ProgramFiles%\7-Zip\7z.exe`，并预留游戏盘 12 GiB 及下载目录约 1.03 GB。已安装补全时，检查和字库修正无需 7-Zip 或联网。不要把 Agent 超时设得短于下载与合并用时。
- 可提前把[原作者 v1.7.6 发布页](https://github.com/suixin0306-crypto/LBEE-Uncensored-Patch/releases/tag/v1.7.6)的 `LBEE_Uncensored_Patch_v1.7.6_setup.exe` 放在工具旁。程序会核对 SHA-256。下载中断后可重试，保留同目录的 `.lbee.part` 文件。代理不支持续传时会从头接收。不要替换成其他版本。

## 验收和异常

| 退出码 | 含义与处理 |
| --- | --- |
| 0 | 校验通过，最后一行应为 `0 READY`。已安装时重复部署只检查。 |
| 10 | `NEEDS_FONT` 表示补全资源完整，运行 `--deploy` 备份并安装字库修正，无需下载补全包。 |
| 11 | 需要安装 v1.7.6。 |
| 20 | 参数、游戏目录或自动识别失败。核对唯一目录后指定 `--game`。 |
| 21 | 文件缺失、校验失败、游戏正在运行或存在旧备份冲突。先看错误文件名。 |
| 22 | 缺少 7-Zip 或游戏盘空间不足。 |
| 23 | 原版安装器下载或校验失败。检查网络、写入权限和原文件来源。 |
| 24 | 暂存、语音合并、文件替换或最终校验失败。保留日志和备份，检查回滚结果。 |

校验覆盖 12 个文件，包括剧情、语音、图片、字库和汉化 DLL。只验证已知版本的文件，未验证游戏内显示或存档兼容性。对其他模组或资源版本，校验不匹配也可能表示版本差异，请勿自动强制覆盖。

首次部署会用已校验的原包提取资源和语音合并工具，在游戏目录内的独立暂存目录合并语音、修正字库并校验，再依次替换文件。变动前的文件保存在 `files\LBEE_ZH_H_backup` 和 `files\VOICE0.PAK.bak`。只修字库时备份为 `files\FONT.PAK.before-apply-*.bak`。替换出错时程序会尝试回滚，意外断电或强制终止时无法保证回滚。发现 `STAGING_REMAINS`、回滚错误或未知备份时请先报告，勿自行删除。

正常的 `--deploy` 不需要 Agent 操作浏览器、输入密码或更改系统执行策略。首次安装使用的工具和资源来自上游原包，详见[来源与说明](README.md#来源与致谢)。
