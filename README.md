<img src="WinUI/Assets/FontFix.png" alt="" align="right" width="72" height="72">

# LBEE FontFix · 简体中文汉化与排版修正

适用于 Steam 版《Little Busters! English Edition》。本工具可安装简体中文汉化补丁或补全包。已安装 Jack-Myth 2026.10.1 或 Oya4me v1.7.6 的玩家，可以单独修正对白中部分汉字高低不齐的问题。

**[下载 LBEE-FontFix-v1.1.3.exe（约 71 MB）](https://github.com/MinazukiBo/LBEE-FontFix/releases/download/v1.1.3/LBEE-FontFix-v1.1.3.exe)**　[更新说明](https://github.com/MinazukiBo/LBEE-FontFix/releases/tag/v1.1.3)　[校验文件](https://github.com/MinazukiBo/LBEE-FontFix/releases/download/v1.1.3/SHA256SUMS.txt)

推荐使用 64 位 Windows 10 22H2 或 Windows 11。只需下载上面的 EXE，双击即可打开。安装汉化时，工具会按需下载补丁。

如果只想安装最新版简体中文汉化，请直接使用 [Jack-Myth 的 Steam 补丁](https://github.com/Jack-Myth/LBEE_TranslationPatch/releases/latest)。**[2026.12.19 版](https://github.com/Jack-Myth/LBEE_TranslationPatch/releases/tag/2026.12.19) 已修正排版，无需再用本工具。**

## 我该选哪一项？

| 现在的游戏版本 | 你想做什么 | 在工具中选择 |
| --- | --- | --- |
| Jack-Myth 2026.10.1 或 Oya4me v1.7.6 | 只调整对白中汉字的上下位置，保留当前汉化 | **仅修正排版** |
| Steam 原版或 Jack-Myth 2026.10.1 | 安装 Oya4me v1.7.6，补全剧情、图片和语音 | **补全包汉化** |
| Steam 原版 | 安装 Jack-Myth 2026.10.1 旧版汉化，保留原版语音 | **独立汉化** |

两种汉化都包含排版修正。已用 v1.1.0 至 v1.1.2 完成安装或修正的玩家，无需重复操作。以后撤销时可直接使用 v1.1.3。

## v1.1.3 更新了什么？

- 撤销成功后，工具会核对并清理本次撤销已用完的备份。安装失败并成功回滚后，也会清理本次新增的备份。旧版遗留的无记录目录不会自动删除。
- 写入操作标记失败时，未写完的标记不会留在撤销目录。临时文件或备份清理不完整时，工具会显示路径，请保留文件并核对提示。
- 用本版撤销全部操作并确认没有警告后，可以在同一 Windows 账号下移动游戏目录。仍有撤销记录时请先保留原路径。旧版已经写出的空记录仍需在原路径读取。

## 对存档有什么影响？

- **仅修正排版或仅撤销排版**　只改动中文字库，不更换剧情脚本，也不修改存档文件。
- **安装独立汉化或补全包**　会更换剧情脚本，安装前的存档可能无法读取。请先自行备份存档，安装后建议开新档。
- **撤销独立汉化或补全包**　会恢复安装前的剧情脚本。在当前汉化版本下新建或覆盖的存档，撤销后可能无法读取。请在撤销前自行备份存档。

**工具的游戏文件备份不含存档。** 工具不会检查存档能否读取，也不会转换或恢复存档。[查看存档备份方法](#怎么备份存档)

## 安装步骤

1. **退出游戏。** 如果要安装汉化或补全包，先备份存档。把工具保存在允许写入的文件夹中，方便下载中断后续传。
2. **打开工具，核对游戏目录。** 如果没有自动找到游戏，点“浏览…”，选择同时包含 `LITBUS_WIN32.exe` 和 `files` 的文件夹。
3. **选择操作。** 点右下角的“修正排版”“安装补全包”或“安装独立汉化”，核对提示后确认。等工具提示完成再启动游戏。

选择“独立汉化”后，请按 Jack-Myth 窗口的提示按键，完成后关闭该窗口。如果弹窗要求另选游戏目录，请取消安装。安装成功后，在游戏中选择英文即可显示简体中文。

## 补丁大小和安装空间

补全包约 **1.03 GB**。安装时还要临时复制部分游戏本体文件、合并语音并备份原文件。下表列出游戏本体安装完成后，游戏所在盘还需留出的空间。

| 安装方式 | 需要下载的补丁 | 所需可用空间 |
| --- | --- | --- |
| 在线安装补全包或续传 | 完整补丁约 1.03 GB | 至少 18 GiB |
| 使用本地完整补全包 | 无需下载 | 至少 16 GiB |
| 安装独立汉化 | 约 33 MB，已有完整包时无需下载 | 至少 6 GiB |

按本次安装方式预留空间即可，16 GiB 和 18 GiB 无需相加。单独修正排版和撤销操作均无需下载补丁。

## 怎么备份存档？

退出游戏后，在下面两个位置查找存档。将找到的 `remote` 或 `savedata` 文件夹完整复制到游戏目录以外的位置。如果两处都有文件，请分别备份，保留各自的文件夹名称。

- Steam 安装目录下的 `userdata\<你的账号目录>\635940\remote`
- `%APPDATA%\VisualArts\Little Busters! English Edition\savedata`

## 常见问题

<details>
<summary>下载中断了，怎么继续？</summary>

如果想暂停，点“取消下载”，等工具显示保存结果后再关闭。强行退出可能丢失本次新增的进度。

如果进度已保存，保留工具旁以 `.lbee.resume` 结尾的文件。用同一个 Windows 账号从原文件夹打开工具，再选同一项安装。服务器不支持续传时，工具会重新下载。

也可以从原作者的发布页下载对应版本的完整补丁，放在工具所在的文件夹。请保留以下文件名，无需解压或手动运行。

- [独立汉化 2026.10.1](https://github.com/Jack-Myth/LBEE_TranslationPatch/releases/tag/2026.10.1)　`LBEE_TranslationPatch.zip`
- [补全包 v1.7.6](https://github.com/suixin0306-crypto/LBEE-Uncensored-Patch/releases/tag/v1.7.6)　`LBEE_Uncensored_Patch_v1.7.6_setup.exe`

</details>

<details>
<summary>按钮点不了，或者提示版本不匹配怎么办？</summary>

先核对游戏目录和已安装的汉化版本。Steam 原版需要先安装汉化，排版已经修正时无需重复操作。若检查未通过，点“查看详情”核对具体文件。请勿在其他版本上叠加安装。

如果提示发现旧备份或上次操作中断，请保留现有文件和备份。不要删除 `.lbee-history` 或 `.lbee-stage-*` 文件夹来强行重装。

如果安装独立汉化时提示路径含空格，请检查 Windows 临时目录（`TEMP`）的路径，无需移动游戏。

</details>

<details>
<summary>如何撤销排版修正或汉化？</summary>

退出游戏，用原来的 Windows 账号打开工具，选择要撤销的那一项。

- 只想恢复修正前的字库，选“仅修正排版”，再点“仅撤销排版”。当前汉化会保留。
- 想恢复安装前的游戏文件，先自行备份存档。选“独立汉化”或“补全包汉化”，再点“撤销独立汉化”或“撤销补全包”。

只能撤销本工具在当前游戏目录中有完整记录的操作。做过多次修改时，从最近一次开始撤销。请保留游戏目录下的 `.lbee-history` 文件夹。撤销无法找回已被覆盖的存档。

</details>

<details>
<summary>怎样确认下载的是这一版？</summary>

程序未签名。请从[正式版发布页](https://github.com/MinazukiBo/LBEE-FontFix/releases/tag/v1.1.3)下载 `LBEE-FontFix-v1.1.3.exe`，并核对 SHA-256。校验值不一致时请勿运行。

```text
d7810be476e87c7604d096e14bcf913bb28132d0829ebfb4700e2859744e0470
```

旧版 v1.0.0 和 v1.0.1 的附件都叫 `LBEE-FontFix.exe`，操作方式与本版不同。请勿按本页步骤运行旧版程序。

</details>

## 来源与致谢

游戏由 Key / VISUAL ARTS 制作发行，请支持正版。感谢 [Jack-Myth](https://github.com/Jack-Myth/LBEE_TranslationPatch) 提供简体中文汉化，感谢 [Oya4me](https://github.com/suixin0306-crypto/LBEE-Uncensored-Patch) 提供补全包。请遵守原作者的使用说明，补全包仅供个人学习交流。

本工具为非官方作品，不包含游戏、汉化包或存档。[第三方组件说明](https://github.com/MinazukiBo/LBEE-FontFix/releases/download/v1.1.3/THIRD-PARTY-NOTICES.txt)
