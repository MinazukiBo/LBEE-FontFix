# Little Busters! English Edition 简体中文汉化与排版修正

这个工具可直接为 Windows Steam 版安装 Jack-Myth 简体中文汉化，修正中文对白里汉字上下不齐的问题，也可选补全包汉化或只修正已有汉化的排版。

**[下载 1.1.0 预览版 1（LBEE-FontFix-Preview.exe）](https://github.com/MinazukiBo/LBEE-FontFix/releases/download/v1.1.0-preview.1/LBEE-FontFix-Preview.exe)** · [预发布说明](https://github.com/MinazukiBo/LBEE-FontFix/releases/tag/v1.1.0-preview.1) · [自行构建](#从源码构建)

以下三条路线已在 Windows 上用模拟文件做隔离测试，尚未用真实游戏验证。预览版未签名，建议先备份存档，再用独立的游戏副本测试。

仓库中的 `LBEE-FontFix.exe` 和 [Releases 里的 v1.0.1](https://github.com/MinazukiBo/LBEE-FontFix/releases/tag/v1.0.1) 仍是旧版。旧版只有在已装且通过校验的 v1.7.6 补全上才能直接修字库，仅有独立汉化时会进入补全安装流程，撤销也只恢复字库。[旧版操作说明](https://github.com/MinazukiBo/LBEE-FontFix/blob/v1.0.1/README.md)

| 选择 | 适用的起点 | 实际更改 | 需要补全吗 | 撤销后 |
| --- | --- | --- | --- | --- |
| **独立汉化 + 排版** | 通过校验的 Steam 原版 | 安装 Jack-Myth 2026.10.1 的中文剧情、界面图片、字库和汉化 DLL，修正排版。保留原版语音 | 不需要 | 恢复 Steam 原版，移走本次新增的 DLL |
| **补全包汉化 + 排版** | Steam 原版或受支持的 Jack-Myth 独立汉化 | 安装 Oya4me v1.7.6 所含的汉化与补全，更新剧情、图片、语音和字库，修正排版 | 会安装 | 恢复安装前的原版或独立汉化，包括当时的排版状态 |
| **仅修正排版** | 已装受支持的独立汉化或补全包汉化，排版尚未修正 | 离线只改 `files\FONT.PAK`，保留剧情、图片、语音和 DLL | 不需要 | 还原修正前的字库，保留已有汉化和补全 |

**存档请自行备份。** 三条路线和撤销都不移动、转换、覆盖或删除存档。独立汉化会修改脚本，Jack-Myth 提醒旧档可能损坏。首次安装独立汉化或补全后请开新档。仅改排版无需开新档。撤销文件改动不能转换存档，也不保证旧档兼容。

## 怎么选、怎么用

1. 退出游戏，打开下载或自行构建的 `LBEE-FontFix-Preview.exe`。核对自动识别的目录，或点“浏览”选择含 `LITBUS_WIN32.exe` 和 `files` 的游戏根目录。打开和重新检查都只读。
2. 在下拉框中选择路线，核对当前状态和按钮。未经汉化的原版不能直接修排版。遇到未知版本或混装资源时请先核对文件。若有 `files` 下的 `LBEE_ZH_H_backup`、`VOICE0.PAK.bak` 或 `template`，两条安装路线都会停止，请保留并核对这些文件。仅排版仍可用于通过校验的汉化。
3. 确认操作后等待校验和写入结束。**独立汉化**会弹出 Jack-Myth 原程序，请阅读说明、按键并关闭完成提示。程序收到的是暂存副本路径，若意外要求手选游戏目录请取消，不要选真实目录。进游戏后选择英文显示中文。**补全包**只提取必要文件，并在副本上运行语音合并工具，不启动会处理旧存档的补全向导。
4. 完成后重新检查。校验通过表示已知文件符合预期。游戏启动、显示效果和存档兼容性仍需在 Windows 实机确认。命令行操作见 [Agent 检查、安装与撤销](README-AGENT.md)。

## 如何撤销

在下拉框中选中要撤销的路线，点左下角对应的撤销按钮，核对路径和恢复范围后确认。

- 安装时附带的排版可以单独撤销。选第 3 项“仅撤销排版”即可恢复该汉化自带的中文字库。也可直接撤销整次安装。
- 每次新操作独立记录，按从新到旧的顺序撤销。例如先装独立汉化，再装补全，须先撤销补全才可撤销独立汉化。单独撤销排版后又重新修正的，也要先撤销最新这次排版。
- **只能撤销本预览版在当前目录记录的操作。** 已由其他工具安装的汉化可以只修排版，撤销这次排版不会卸载原有汉化。旧版的 `FONT.PAK.before-*.bak`、`LBEE_ZH_H_backup` 或 `VOICE0.PAK.bak` 不能作为本版的整套撤销凭据。
- 游戏目录内的 `.lbee-history` 保存每次操作的备份和受当前 Windows 用户保护的清单。请保留原目录、账号和备份。撤销会校验当前文件与备份，只移走本工具新增且仍匹配的文件，已用过的备份仍会保留。若后续修改、清单损坏或备份缺失导致校验失败，不强行恢复。
- 写入出错时会尝试回滚。若提示中断或回滚不完整，请保留 `.lbee-history` 和 `.lbee-stage-*`，记录报错并人工核对。不要自行删除 `pending` 或强制重试。

## 下载与空间

| 路线 | 预览版按需获取的上游文件 | 游戏盘可用空间 |
| --- | --- | --- |
| 独立汉化 | [Jack-Myth Steam ZIP](https://github.com/Jack-Myth/LBEE_TranslationPatch/releases/tag/2026.10.1) `LBEE_TranslationPatch.zip`，约 33 MB | 至少 6 GiB，另需可写且路径不含空格的 `TEMP` 目录 |
| 补全包 | [Oya4me v1.7.6](https://github.com/suixin0306-crypto/LBEE-Uncensored-Patch/releases/tag/v1.7.6) `LBEE_Uncensored_Patch_v1.7.6_setup.exe`，约 1.03 GB | 至少 16 GiB |
| 仅排版及所有撤销 | 不下载 | 预留字库或待恢复文件的副本空间 |

可以把对应原包放在预览版程序旁边，文件名保持不变。下载中断时工具会尝试在程序旁保存 `.lbee.part` 进度，重试时从已有进度的副本续传，不覆盖现有缓存。若文件或缓存损坏，请先移到别处再重试。原包 SHA-256 不符时停止。程序未签名，仓库不分发上游汉化包、游戏资源或存档。

## 修改范围

字库修正检查了 8 个字号的 10,899 个补入或重绘字形。以同字号原有汉字的垂直中心中位数为参照，用 7 组透明度阈值复核偏差。以 28 号对白里的“搜寻队员”为例，“寻”和“员”各下移 1 像素，与“搜”和“队”对齐。

相对汉化原版，共调整 2,184 个字形，涉及 1,468 个不同汉字。字形图片、字宽和字符映射保持原样。

### 查询单个汉字

打开 [offsets.csv](offsets.csv)，搜索汉字并核对字号。例如 `857694,1,28,寻` 表示把 28 号“寻”的纵向偏移设为向下 1 像素。`Offset` 是文件里的字节位置，`Shift` 才是像素值。表格用于查阅和构建，运行已发布的 EXE 无需另下 CSV。

[查看字段定义、各字号统计和只读校验方法](OFFSETS.md)

| 校验对象 | SHA-256 |
| --- | --- |
| LBEE-FontFix-Preview.exe v1.1.0-preview.1 | `7e237384bf33bafadc13223cb4865daf793ed42cd4bc7ba9bfb7b5adb3b94c88` |
| LBEE-FontFix.exe v1.0.1 | `96E368050311F43A0D34A14DFBC47E0B9D7E27726CAFA0243C344E5F3DA26ED5` |
| Jack-Myth 2026.10.1 Steam ZIP | `AB3DF88EB98C3E03E72B4A567AB0D67B75B8A9E6517F34767DB89611360761D0` |
| 原作者 v1.7.6 安装器 | `570064BA249594A96495995AD65F0F6D08BEA40348B4B06F920EC1082E5AC4C6` |
| 修正前 FONT.PAK | `3FFF3BB234B3954FB6A4F78CB12CAA8955326AA5B83E296E3292C447ADDFCD04` |
| 修正后 FONT.PAK | `2E0C007A52DF65461A51A8D9E0307943D451C5C5FEA5B981DAD4926B7954655D` |

## 从源码构建

在安装 .NET Framework 4.8 的 Windows 64 位系统上，在本分支根目录打开 PowerShell。以下命令输出单独的预览版，不覆盖仓库中的已发布 EXE。

```powershell
& "$env:SystemRoot\Microsoft.NET\Framework64\v4.0.30319\csc.exe" /nologo /codepage:65001 /optimize+ /target:winexe /reference:System.Security.dll /reference:System.IO.Compression.dll /reference:System.Drawing.dll /reference:System.Windows.Forms.dll /resource:offsets.csv,offsets.csv /out:LBEE-FontFix-Preview.exe Patch.cs FontFix.cs Agent.cs Resources.cs Download.cs Packages.cs History.cs Operations.cs
```

### 隔离测试

使用 Python 3.9+ 运行 `python tools/test_routes.py`。脚本在临时目录编译使用合成指纹、偏移表和模拟上游输出的测试程序，验证真实的命令行分派、文件保护、分层撤销及失败回滚。Windows 使用上述框架编译器，Linux 可用 Mono 和 mcs。无需游戏，不下载或运行上游程序。

`python tools/verify_offsets.py` 只读核查偏移表和旧版 v1.0.1 EXE。`tools/test_guards.py` 仍针对已发布 EXE，不能代替预览版测试。

## 来源与致谢

- 游戏由 Key / VISUAL ARTS 制作发行，请支持正版。
- 补全及安装向导来自 Oya4me 的 [LBEE-Uncensored-Patch](https://github.com/suixin0306-crypto/LBEE-Uncensored-Patch)。请遵守原作者个人学习交流用途的说明。
- 中文汉化来自 Jack-Myth 的 [LBEE_TranslationPatch](https://github.com/Jack-Myth/LBEE_TranslationPatch/releases/tag/2026.10.1)。

本工具没有获得上述作者的官方背书。各项原作及上游资源的权利归各自权利人所有。
