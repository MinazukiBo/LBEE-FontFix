# Little Busters! English Edition 中文字库对齐修正

**[下载 LBEE-FontFix.exe（v1.0.1）](https://github.com/MinazukiBo/LBEE-FontFix/releases/download/v1.0.1/LBEE-FontFix.exe)** · [发布说明](https://github.com/MinazukiBo/LBEE-FontFix/releases/tag/v1.0.1)

本工具用于修正 Windows Steam 版中文对白中汉字上下错位的问题。双击打开后先检查游戏文件。

- **已装 Oya4me 的 v1.7.6 补全**时，只有主程序、补全资源和字库均与支持的版本匹配并通过校验，才能直接修正字库。仅修字库无需开新档。
- **只有 Jack-Myth 独立汉化，或仍是 Steam 原版**时，通过安装前检查后会进入补全安装流程，不能单独修字库。首次安装补全前请备份存档，安装后请开新档。
- **撤销修正**只将字库恢复到汉化原版，保留汉化、补全和存档。

这是独立的非官方工具。仓库不包含游戏、完整字库、翻译文本、存档或原作者的安装包。

**[Agent 检查与部署说明](README-AGENT.md)** · 默认只运行 `--check`，明确授权后才运行 `--deploy`。

## 图形界面安装

1. 退出游戏并备份存档。**首次安装补全后请开新档。** [补全作者的说明](https://github.com/suixin0306-crypto/LBEE-Uncensored-Patch/releases/tag/v1.7.6)提到安装向导会提示备份并移走旧存档。仅应用字库修正无需重开。
2. 从 [Releases](https://github.com/MinazukiBo/LBEE-FontFix/releases/tag/v1.0.1) 下载 **LBEE-FontFix.exe** 到可写目录，双击打开。只需要这一个文件。程序未进行代码签名，可核对下方 SHA-256 或从源码构建。
3. 核对识别出的 Steam 游戏目录。需要手动选择时，点“浏览”并选择包含 `LITBUS_WIN32.exe` 的目录。
4. 根据检查结果操作。下表沿用已发布的 **v1.0.1 EXE** 的界面文字，本分支源码调整了部分提示和按钮名称。

   | 界面提示 | 下一步 |
   | --- | --- |
   | “已就绪” | 字库已修正，无需重复安装。 |
   | “安装字库修正” | 点击后自动备份并修正字库，跳过补全下载。 |
   | “一键安装”或“继续下载” | 确认要安装补全后再点击。工具按需从 Oya4me 的 GitHub 下载约 1.03 GB 的安装器，验证 SHA-256 后打开原向导。选择同一游戏目录并处理存档提示。完成后关闭向导，先别启动游戏，等待工具校验资源并修正字库。 |

5. “已就绪”只表示指定文件校验通过。工具未测试游戏能否启动、其他模组或旧存档是否兼容。若发现其他补全版本或安装残留，请保留备份，查阅补全作者的安装说明。

下载期间可以点“取消下载”或关闭窗口。工具保留同目录的 `.lbee.part` 进度，下次打开后点“继续下载”。网络中断后也可以重试。如果代理或服务器忽略续传请求，会从头接收。安装和写入阶段请等待完成。

网络较慢时可从[原发布页](https://github.com/suixin0306-crypto/LBEE-Uncensored-Patch/releases/tag/v1.7.6)下载 `LBEE_Uncensored_Patch_v1.7.6_setup.exe`，放在 `LBEE-FontFix.exe` 旁边。工具仍会检查安装器的 SHA-256。

## 检查或撤销修正

打开程序会自动检查。选择“仅撤销字库修正”并确认后，工具会将字库恢复到汉化原版，保留汉化和补全。

单独修正或撤销字库时，工具会在游戏的 `files` 目录保留 `FONT.PAK.before-*.bak`。遇到未知字库会停止。已安装补全时，工具在后台读取约 6 GB 数据，校验游戏主程序和 12 个资源文件的 SHA-256，包括剧情脚本、语音、图片、汉化 DLL 和字库。其中 `OTHCG.PAK` 可来自独立汉化或补全包内置汉化，但剧情脚本仍须匹配 v1.7.6 补全。

### 校验范围和其他模组

- v1.0.1 在所有安装状态下都校验游戏主程序。
- 首次安装仅接受已识别的 Steam 原版剧情脚本或 Jack-Myth 独立汉化脚本。遇到未知的 `SCRIPT.PAK` 或不匹配的 `LITBUS_WIN32.exe` 时，工具会停止并显示文件名。请保留现有文件和备份，先核实游戏版本及模组来源。
- 首次安装会替换剧情、语音和图片等文件。程序无法识别所有图片及其他模组，请在安装前单独备份。原向导里务必选择刚刚检查过的目录。

## 修改范围

字库修正检查了 8 个字号的 10,899 个补入或重绘字形。以同字号原有汉字的垂直中心中位数为参照，用 7 组透明度阈值复核偏差。以 28 号对白里的“搜寻队员”为例，“寻”和“员”各下移 1 像素，与“搜”和“队”对齐。

相对汉化原版，共调整 2,184 个字形，涉及 1,468 个不同汉字。字形图片、字宽和字符映射保持原样。

### 查询单个汉字

打开 [offsets.csv](offsets.csv)，搜索汉字并核对字号。例如 `857694,1,28,寻` 表示把 28 号“寻”的纵向偏移设为向下 1 像素。`Offset` 是文件里的字节位置，`Shift` 才是像素值。表格用于查阅和构建，运行已发布的 EXE 无需另下 CSV。

[查看字段定义、各字号统计和只读校验方法](OFFSETS.md)

| 校验对象 | SHA-256 |
| --- | --- |
| LBEE-FontFix.exe v1.0.1 | `96E368050311F43A0D34A14DFBC47E0B9D7E27726CAFA0243C344E5F3DA26ED5` |
| 原作者 v1.7.6 安装器 | `570064BA249594A96495995AD65F0F6D08BEA40348B4B06F920EC1082E5AC4C6` |
| 修正前 FONT.PAK | `3FFF3BB234B3954FB6A4F78CB12CAA8955326AA5B83E296E3292C447ADDFCD04` |
| 修正后 FONT.PAK | `2E0C007A52DF65461A51A8D9E0307943D451C5C5FEA5B981DAD4926B7954655D` |

## 从源码构建

在装有 .NET Framework 4.8 的 64 位 Windows 上，在项目目录打开 PowerShell，运行下面的命令。编译器会把偏移表嵌入单文件程序。不同构建的时间戳等元数据可能导致 EXE 哈希不同。

```powershell
& "$env:SystemRoot\Microsoft.NET\Framework64\v4.0.30319\csc.exe" /nologo /codepage:65001 /optimize+ /target:winexe /resource:offsets.csv,offsets.csv /out:LBEE-FontFix.exe Patch.cs FontFix.cs Agent.cs Resources.cs Download.cs
```

### 安装保护回归测试

开发者可在 Windows 上用 Python 3.9 或更高版本运行 `python tools/test_guards.py "D:\SteamLibrary\steamapps\common\Little Busters! English Edition"`，将路径换成本机 Steam 游戏目录。脚本只从该目录读取主程序和剧情脚本，在临时目录中模拟损坏的主程序和同尺寸的未知脚本，检查 `--check` 和 `--deploy` 是否均返回 21 并保留文件原样。

## 来源与致谢

- 游戏由 Key / VISUAL ARTS 制作发行，请支持正版。
- 补全及安装向导来自 Oya4me 的 [LBEE-Uncensored-Patch](https://github.com/suixin0306-crypto/LBEE-Uncensored-Patch)。请遵守原作者个人学习交流用途的说明。
- 中文汉化来自 Jack-Myth 的 [LBEE_TranslationPatch](https://github.com/Jack-Myth/LBEE_TranslationPatch/releases/tag/2026.10.1)。

本工具没有获得上述作者的官方背书。各项原作及上游资源的权利归各自权利人所有。
