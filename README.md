# Little Busters! English Edition 中文字库对齐修正

适用于 Windows Steam 版。双击 **LBEE-FontFix.exe**，按需获取 Oya4me 的 v1.7.6 补全及汉化安装器，再对齐中文对白里上下错位的汉字。

这是独立的非官方工具。仓库只包含工具、源码和字形偏移量，不包含游戏、字库、翻译文本、存档或原作者的安装包。

**[Agent 一键部署说明](README-AGENT.md)** · 支持 `--check` 和 `--deploy`，可静默安装并按退出码验收。

## 图形界面安装

1. 退出游戏并备份存档。**从旧汉化切换到补全版，请开新档。** [原作者的说明](https://github.com/suixin0306-crypto/LBEE-Uncensored-Patch/releases/tag/v1.7.6)提到安装向导会提示备份并移走旧存档。仅应用字库修正无需重开。
2. 下载 [LBEE-FontFix.exe](./LBEE-FontFix.exe) 到可写目录，双击打开。只需要这一个文件。程序未进行代码签名，可核对下方 SHA-256 或从源码构建。
3. 核对识别出的 Steam 游戏目录。需要手动选择时，点“浏览”并选择包含 `LITBUS_WIN32.exe` 的目录。
4. 按界面提示点“一键安装”。若 v1.7.6 资源校验通过，则跳过下载，直接显示“安装字库修正”或“已就绪”。首次安装会从作者的 GitHub 下载约 1.03 GB 的安装器，验证 SHA-256 后打开原向导。在原向导里确认同一个游戏目录并处理存档提示。完成后关闭向导，先别启动游戏。
5. 等到显示“已就绪”再打开游戏。若发现其他补全版本或安装残留，请保留备份，查阅原作者的升级说明。

已安装前两版字库修正时，点 **升级字库修正**。程序会备份当前字库再写入精修版。已通过 v1.7.6 资源校验的安装无需重新下载或重开存档。撤销操作会还原到汉化补丁自带的中文字库。如需回到上一次修正版，可使用升级时保留的备份。

下载期间可以点“取消下载”或关闭窗口。工具保留同目录的 `.lbee.part` 进度，下次打开后点“继续下载”。网络中断后也可以重试。如果代理或服务器忽略续传请求，会从头接收。安装和写入阶段请等待完成。

网络较慢时可从[原发布页](https://github.com/suixin0306-crypto/LBEE-Uncensored-Patch/releases/tag/v1.7.6)下载 `LBEE_Uncensored_Patch_v1.7.6_setup.exe`，放在 `LBEE-FontFix.exe` 旁边。工具仍会检查安装器的 SHA-256。

## 检查或撤销修正

打开程序会自动检查。只有点击安装或撤销按钮才会开始修改。选择“仅撤销字库修正”可恢复修正前的中文字库，保留汉化和补全。

每次写入前先验证输入和待写入文件，替换时在游戏的 `files` 目录保留 `FONT.PAK.before-*.bak`。遇到未知字库会停止。工具在后台读取约 6 GB 数据，校验 12 个文件的 SHA-256，包括剧情脚本、语音、图片、汉化 DLL 和字库。已知的旧汉化与原包两种 `OTHCG.PAK` 均受支持。校验失败时会显示异常文件名。其他模组修改过的文件也可能导致校验失败，请先核对版本。

## 修改范围

检查了 8 个字号的 10,899 个补入或重绘字形。以同字号原有汉字的垂直中心中位数为参照，用 7 组透明度阈值复核偏差。精修版在上一版基础上微调 76 个字形，其中 22 个 16 号字恢复到初始位置。28 号字中的“缸、网、膛、贝、阴、骂”各下移 1 像素，“搜寻队员”保持上一版的位置。

相对汉化原版，最终调整 2,184 个字形，涉及 1,468 个不同汉字。垂直偏移为 −1、+1 或 +2 像素。16 号信息表在包内有两份，实际变化共 2,890 字节。`offsets.csv` 保存 2,934 个绝对位置及目标偏移，其中 44 行用零值撤回旧版的过度修正。字形图片、字宽和字符映射保持原样。

| 校验对象 | SHA-256 |
| --- | --- |
| LBEE-FontFix.exe | `14D2ECF424E14B96AB06A9CAC8F165DA903F0487F938BCD7827355CD44D817D4` |
| 原作者 v1.7.6 安装器 | `570064BA249594A96495995AD65F0F6D08BEA40348B4B06F920EC1082E5AC4C6` |
| 修正前 FONT.PAK | `3FFF3BB234B3954FB6A4F78CB12CAA8955326AA5B83E296E3292C447ADDFCD04` |
| 精修版 FONT.PAK | `2E0C007A52DF65461A51A8D9E0307943D451C5C5FEA5B981DAD4926B7954655D` |

## 从源码构建

在装有 .NET Framework 4.8 的 64 位 Windows 上，在项目目录打开 PowerShell，运行下面的命令。编译器会把偏移表嵌入单文件程序。不同构建的时间戳等元数据可能导致 EXE 哈希不同。

```powershell
& "$env:SystemRoot\Microsoft.NET\Framework64\v4.0.30319\csc.exe" /nologo /codepage:65001 /optimize+ /target:winexe /resource:offsets.csv,offsets.csv /out:LBEE-FontFix.exe Patch.cs FontFix.cs Agent.cs Resources.cs Download.cs
```

## 来源与致谢

- 游戏由 Key / VISUAL ARTS 制作发行，请支持正版。
- 补全及安装向导来自 Oya4me 的 [LBEE-Uncensored-Patch](https://github.com/suixin0306-crypto/LBEE-Uncensored-Patch)。请遵守原作者个人学习交流用途的说明。
- 中文汉化来自 Jack-Myth 的 [LBEE_TranslationPatch](https://github.com/Jack-Myth/LBEE_TranslationPatch/releases/tag/2026.10.1)。

本工具没有获得上述作者的官方背书。各项原作及上游资源的权利归各自权利人所有。
