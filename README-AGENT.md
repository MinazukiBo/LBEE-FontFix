# Agent 一键部署指南

适用于 Windows 10/11 x64、.NET Framework 4.8 和 Steam 正版 Little Busters! English Edition。目标是 Oya4me 的 v1.7.6 补全、Jack-Myth 的中文汉化和本项目的字库对齐修正。

## 复制给 Agent 的指令

> 请按 README-AGENT.md 部署 LBEE-FontFix。使用已授权的本地副本或仓库，核对 EXE 哈希并确认目标 Steam 目录。运行 --deploy，等进程退出，再用 --check 验收。报告目标路径、退出码、备份位置和未完成项。不要启动游戏、结束游戏进程、改动存档或清空旧备份。

只检查时使用 `--check`，不会下载、安装或改动游戏。只有用户要求安装时才使用 `--deploy`。部署前退出游戏。首次安装补全前请另行备份重要存档。命令行模式保留现有存档，不会移动或转换存档。上游要求补全后开新档，仅修字库无需重开。

## 一条命令部署

从 [LBEE-FontFix v1.0.0](https://github.com/MinazukiBo/LBEE-FontFix/releases/download/v1.0.0/LBEE-FontFix.exe) 下载单文件程序，在包含 `LBEE-FontFix.exe` 的可写目录运行。自动识别唯一的 Steam 安装位置。以下示例使用 PowerShell，适用于 Windows PowerShell 5.1 和 PowerShell 7。

```powershell
$exe = (Resolve-Path -LiteralPath '.\LBEE-FontFix.exe').Path
if ((Get-FileHash -LiteralPath $exe -Algorithm SHA256).Hash -ne '4C453AEEA3257977848B8FB0292F3B8D3BC5A36FA41AB6C95620D32914A6792B') { throw 'EXE 校验失败' }
$log = [IO.Path]::GetTempFileName()
$p = Start-Process -FilePath $exe -ArgumentList '--deploy' -Wait -PassThru -WindowStyle Hidden -RedirectStandardOutput $log
Get-Content -LiteralPath $log -Encoding UTF8
if ($p.ExitCode -ne 0) { throw "部署未完成，退出码 $($p.ExitCode)。日志 $log" }
```

- 指定路径时把上面单引号内的 `--deploy` 改成 `--deploy --game "D:\SteamLibrary\steamapps\common\Little Busters! English Edition"`，替换为实际路径。使用游戏根目录，路径末尾不加反斜杠。
- 单独验收时把 `--deploy` 换成 `--check`，使用相同目录。只读检查返回 10 或 11 会触发示例中的异常，含义见下表。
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
