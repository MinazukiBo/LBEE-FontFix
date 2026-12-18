# 从源码构建

使用 Windows x64、.NET 10 SDK 和 PowerShell。v1.1.2 使用 SDK 10.0.405，依赖版本记录在 `WinUI\packages.lock.json`。在源码根目录运行下列命令，首次还原需要访问 NuGet。输出在 `publish` 目录中。自行构建的文件哈希可能不同。

```powershell
$project = '.\WinUI\LBEE.WinUI.csproj'
dotnet restore $project -r win-x64 -p:Platform=x64 --locked-mode --source https://api.nuget.org/v3/index.json
if ($LASTEXITCODE -ne 0) { throw '还原失败' }
dotnet publish $project -c Release -r win-x64 --self-contained true -p:Platform=x64 --no-restore -o .\publish
```

## v1.1.2 发布文件与字库摘要

| 校验对象 | SHA-256 |
| --- | --- |
| LBEE-FontFix-v1.1.2.exe | `15bddb01920055be0864155872399fb218c433d48d97e787c02ba1766c0cd0f7` |
| LBEE-FontFix.exe v1.0.0 | `4c453aeea3257977848b8fb0292f3b8d3bc5a36fa41ab6c95620d32914a6792b` |
| LBEE-FontFix.exe v1.0.1 | `96E368050311F43A0D34A14DFBC47E0B9D7E27726CAFA0243C344E5F3DA26ED5` |
| Jack-Myth 2026.10.1 Steam ZIP | `AB3DF88EB98C3E03E72B4A567AB0D67B75B8A9E6517F34767DB89611360761D0` |
| Oya4me v1.7.6 安装器 | `570064BA249594A96495995AD65F0F6D08BEA40348B4B06F920EC1082E5AC4C6` |
| 修正前 FONT.PAK | `3FFF3BB234B3954FB6A4F78CB12CAA8955326AA5B83E296E3292C447ADDFCD04` |
| 修正后 FONT.PAK | `2E0C007A52DF65461A51A8D9E0307943D451C5C5FEA5B981DAD4926B7954655D` |
