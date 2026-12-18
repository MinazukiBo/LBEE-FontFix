<img src="WinUI/Assets/FontFix.png" alt="" align="right" width="72" height="72">

# LBEE FontFix · 中文排版修正与汉化安装

**[下载 v1.1.1 正式版（约 71 MB）](https://github.com/MinazukiBo/LBEE-FontFix/releases/download/v1.1.1/LBEE-FontFix-v1.1.1.exe)**　[发布说明](https://github.com/MinazukiBo/LBEE-FontFix/releases/tag/v1.1.1)　[校验文件](https://github.com/MinazukiBo/LBEE-FontFix/releases/download/v1.1.1/SHA256SUMS.txt)

适用于 Steam 版《Little Busters! English Edition》。可安装简体中文汉化或补全包。如果只想修正对白中高低不齐的汉字，选“仅修正排版”就能继续使用原存档。

推荐使用 Windows 10 22H2 或 Windows 11（64 位）。只需下载 `LBEE-FontFix-v1.1.1.exe`，双击即可使用。工具自带运行环境，会按需下载补丁。建议把工具放在“下载”等可写入的文件夹里，方便中断后续传。

已经用 v1.1.0 修正过排版或安装过汉化？这次只更新了工具里的说明和提示，**无需重新安装汉化或再次修正排版**。

## 我该选哪一项？

| 你想做什么 | 在工具中选择 | 适用情况 |
| --- | --- | --- |
| 保留汉化和存档，只调整汉字位置 | **仅修正排版** | 已安装 Jack-Myth 2026.10.1 或 Oya4me v1.7.6，可离线完成 |
| 补全剧情、图片和语音 | **补全包汉化** | 从 Steam 原版或 Jack-Myth 2026.10.1 安装 Oya4me v1.7.6 |
| 安装旧版汉化，保留原版语音 | **独立汉化** | 从 Steam 原版安装 Jack-Myth 2026.10.1 |

两种汉化都包含排版修正，安装后不用再修一次。如果只想安装最新版简体中文，推荐直接使用 [Jack-Myth 的 Steam 汉化补丁](https://github.com/Jack-Myth/LBEE_TranslationPatch/releases/latest)。[2026.12.19 版](https://github.com/Jack-Myth/LBEE_TranslationPatch/releases/tag/2026.12.19) 已修正排版，无需再使用本工具。

## 安装步骤

1. **退出游戏。** 如果要安装独立汉化或补全包，请先备份存档。这两项会更换剧情脚本，旧存档可能无法读取，安装后请开新档。仅修正排版无需开新档。
2. **双击打开工具，确认游戏目录。** 如果没有自动找到游戏，点“浏览…”，选择同时包含 `LITBUS_WIN32.exe` 和 `files` 的文件夹。
3. **选择操作并确认。** 选中上表中的一项，点右下角的“修正排版”“安装补全包”或“安装独立汉化”。核对提示后确认，等工具提示完成再启动游戏。

> **安装独立汉化时**，请按 Jack-Myth 窗口的提示按键，完成后关闭该窗口。如果它要求另外选择游戏目录，请取消。进入游戏后选择英文即可显示中文。

## 补丁大小和安装空间

**补全包的下载量约为 1.03 GB。** 安装时还要临时复制部分游戏本体文件、合并语音和保存备份。下表列出装好游戏后，游戏所在盘还需留出的可用空间。

| 安装方式 | 补丁大小 | 所需可用空间 |
| --- | --- | --- |
| 独立汉化 | 约 33 MB | 至少 6 GiB |
| 补全包汉化，在线下载或续传 | 约 1.03 GB | 至少 18 GiB |
| 补全包汉化，已有完整安装包 | 约 1.03 GB，无需再下载 | 至少 16 GiB |

补全包按实际安装方式预留空间，两个数值无需相加。仅修正排版和撤销都不需要下载。

## 常见问题

<details>
<summary>下载中断了，怎么继续？</summary>

想暂停时，点“取消下载”，等工具提示已保存进度再退出。不要强行关闭程序，否则可能丢失本次新增的进度。

保留工具旁以 `.lbee.resume` 结尾的文件。用同一 Windows 账号，从原文件夹打开工具，再选同一项安装。服务器不支持续传时，工具会重新下载。

如果在线下载失败，也可以从原作者的发布页下载对应版本的完整补丁，放在工具旁。请保留以下文件名，无需解压或手动运行。

- [独立汉化 2026.10.1](https://github.com/Jack-Myth/LBEE_TranslationPatch/releases/tag/2026.10.1)　`LBEE_TranslationPatch.zip`
- [补全包 v1.7.6](https://github.com/suixin0306-crypto/LBEE-Uncensored-Patch/releases/tag/v1.7.6)　`LBEE_Uncensored_Patch_v1.7.6_setup.exe`

</details>

<details>
<summary>怎么备份存档？</summary>

先退出游戏。工具只备份要修改的游戏文件，请把下列位置中已有的存档文件夹复制到别处。两个位置都有存档时，请分别备份。

- Steam 安装目录下的 `userdata\<你的账号目录>\635940\remote`
- `%APPDATA%\VisualArts\Little Busters! English Edition\savedata`

</details>

<details>
<summary>按钮点不了，或者提示版本不匹配怎么办？</summary>

点“查看详情”核对路径和文件名。Steam 原版需要先安装汉化，排版已修正时无需重复操作。装过其他版本汉化的玩家请先核对兼容版本，不要混装补丁。

如果提示发现旧备份或安装中断，请保留现有文件和备份。不要删除 `.lbee-history` 或 `.lbee-stage-*` 文件夹来强行重装。

如果独立汉化提示临时目录含空格，指的是 Windows 临时目录（`TEMP`）。无需移动游戏文件夹。

</details>

<details>
<summary>如何撤销排版修正或汉化？</summary>

退出游戏，打开工具，选择要撤销的那一项，点左下角的撤销按钮。只想恢复原来的字库时，选择“仅修正排版”，再点“仅撤销排版”，汉化会保留。

只能撤销本工具在当前目录中记录的操作。做过多次修改时，从最近一次开始撤销。请使用原来的 Windows 账号，并保留游戏目录下的 `.lbee-history` 文件夹。撤销不会转换存档。

</details>

<details>
<summary>如何确认下载的文件？</summary>

程序未签名。请从本仓库的[正式版发布页](https://github.com/MinazukiBo/LBEE-FontFix/releases/tag/v1.1.1)下载，核对文件名和 SHA-256。校验值不一致时请勿运行。若下载的是不带版本号的 `LBEE-FontFix.exe`，请改用 v1.1.1，以免误装补全包。

| 文件 | SHA-256 |
| --- | --- |
| `LBEE-FontFix-v1.1.1.exe`（当前版本） | `37e354442368584c787df4bbcb60b08d66f6c5c1ea38cb5891b749ac428c1bc6` |
| `LBEE-FontFix.exe`（旧版 v1.0.1） | `96E368050311F43A0D34A14DFBC47E0B9D7E27726CAFA0243C344E5F3DA26ED5` |

</details>

## 来源与致谢

游戏由 Key / VISUAL ARTS 制作发行，请支持正版。感谢 [Jack-Myth](https://github.com/Jack-Myth/LBEE_TranslationPatch) 提供简体中文汉化，感谢 [Oya4me](https://github.com/suixin0306-crypto/LBEE-Uncensored-Patch) 提供补全包。请遵守原作者的使用说明，补全包仅供个人学习交流。

本工具为非官方作品，不包含游戏、汉化包或存档。[第三方组件说明](https://github.com/MinazukiBo/LBEE-FontFix/releases/download/v1.1.1/THIRD-PARTY-NOTICES.txt)
