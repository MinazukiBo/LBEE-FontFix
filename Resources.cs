using System;
using System.IO;
using System.Security.Cryptography;
using System.Collections.Generic;

internal static class Resources {
    internal const string VanillaFont = "520F9C0E22EDC176E6C62D3CB460CD2C81174E7091F50FB24A85996D4CF9BD9C";
    internal const string BaseVoice = "6FD88F5AC5B497C08A329533E400F0F3AF09E0FE2D9D15149FF460190E50A2BE";
    internal const string BaseExe = "047748C47AB636B5A97954688C9CB3D0EE68DE7960166EB427C4E00F6B3F172D";
    const string ChineseScript = "4FA34B6FD48ECCBAC5398C0F258853A7111626EE8609EA330F95B915CB53BE43";
    // Steam depot 635941, manifest 2520951571952686434. Only used to identify stock game data.
    const string SteamScriptSha1 = "93D8FB32703B6FEDA282EE410AC3E8B99933CAB6";
    internal const string PreviousOth = "95078B8FDA3EC55F149E335AEDCCE12477AAD11C71ACB996D27C5D188C2D6924";
    internal const string Voice = @"files\VOICE0.PAK";
    internal const string Font = @"files\FONT.PAK";
    internal const string Script = @"files\SCRIPT.PAK";
    internal const string Backup = @"files\LBEE_ZH_H_backup";
    internal static readonly Dictionary<string,string> Expected = new Dictionary<string,string> {
        {Script, Patch.Script},
        {"dsound.dll", "14227E93991A69D832CF268FCA9D2E2811E594F16168EFFF2C330F0595A8F95C"},
        {@"files\BATTLE.PAK","C088F9948358EFFE3D8684C6E590F5E22AB1F70258611845CDDA6697DC0A2543"},
        {@"files\GM.PAK","840F743EEE507DFD7D842D52A292D11572E315187CA5FF9679301DFF8CAB16E7"},
        {@"files\OTHCG.PAK","02BF91FF952075F97C1C5D939B42FA8F79AE7B979C199EC3AD653E3003657143"},
        {@"files\PARTS.PAK","12D6699C42BCD0D5F8F42EB6A80186BB06BBBFDA5F6EC407A400E321E99A7C66"},
        {@"files\PT.PAK","A02552DDA12FB72B1260DAAD9E8DB29CE10A4EB0B2BCDEB2769D5CA2BA4A897A"},
        {@"files\SYSCG.PAK","1327C527250E5E2048A0AAE44BA7CED65ADDA8FA1B2DA50B141FD7BD592A7A8E"},
        {@"files\SYSCG2.PAK","FD8F281283DE8950A6FAFE7F22CCC911EAABD99A6A8B1C467683218DB0556FF0"},
        {@"files\EVENTCG.PAK","EC590BA978405E8AC958E92C462554BBB4C080E256F6563BFE65C65175092104"},
        {Voice,"DAF69F66249E9AF391F103D03D34A2E2B00F08393F3DBCAA8A5F34DDD63B4907"}
    };

    internal enum State { NeedsSetup, NeedsFont, CustomFont, Ready }

    internal static void RequireExecutable(string game) {
        if (Patch.Hash(Path.Combine(game,"LITBUS_WIN32.exe")) != BaseExe)
            throw new IOException("LITBUS_WIN32.exe 与已验证的 Steam 版不匹配，请检查主程序版本。");
    }

    internal static string CheckedScript(string game) {
        string path = Path.Combine(game,Script);
        // Keep the same file locked for both digests and return its SHA-256 for staging.
        using (var input = File.OpenRead(path)) {
            string hash = Patch.Hash(path);
            if (hash == Patch.Script || hash == ChineseScript) return hash;
            if (input.Length == 18368940) {
                using (var sha = SHA1.Create())
                    if (BitConverter.ToString(sha.ComputeHash(input)).Replace("-","") == SteamScriptSha1)
                        return hash;
            }
        }
        throw new IOException("无法识别 SCRIPT.PAK，请核对游戏版本和已有模组。已停止安装。");
    }

    internal static void RequirePatchedGame(string game) {
        RequireExecutable(game);
        if (CheckedScript(game) != Patch.Script)
            throw new IOException("SCRIPT.PAK 已变化，请重新检查。");
    }

    internal static State Check(string game, Action<string,int> progress) {
        if (!Patch.Valid(game)) throw new IOException("请选择含 LITBUS_WIN32.exe 的 Steam 游戏目录。");
        RequireExecutable(game);
        foreach (string key in Expected.Keys) {
            if (key != "dsound.dll" && !File.Exists(Path.Combine(game,key)))
                throw new IOException("缺少 " + key + "，请检查游戏文件。");
        }
        if (!File.Exists(Path.Combine(game,Font))) throw new IOException("缺少 FONT.PAK。");
        string font = Patch.Hash(Path.Combine(game,Font));
        var script = CheckedScript(game);
        if (script != Patch.Script) {
            if (Directory.Exists(Path.Combine(game,Backup)) || File.Exists(Path.Combine(game,Voice+".bak")))
                throw new IOException("SCRIPT.PAK 与 v1.7.6 不符，发现既有备份。请先检查原安装状态。");
            if (font != Patch.Before && font != VanillaFont && font != Patch.After && !Patch.IsCompatibleVariant(font))
                throw new IOException("不支持当前 FONT.PAK。请核对游戏版本。");
            progress("核对原版语音", 5);
            if (Patch.Hash(Path.Combine(game,Voice)) != BaseVoice)
                throw new IOException("VOICE0.PAK 与原版不符，可能有其他补丁或安装未完成。");
            return State.NeedsSetup;
        }
        if (font != Patch.After && font != Patch.Before && !Patch.IsCompatibleVariant(font))
            throw new IOException("FONT.PAK 不匹配，请检查汉化版本。");
        int index = 0;
        foreach (var item in Expected) {
            string path = Path.Combine(game,item.Key);
            progress("正在校验 " + Path.GetFileName(path), 5 + index++ * 80 / Expected.Count);
            if (!File.Exists(path)) throw new IOException("缺少 " + item.Key + "。");
            if (item.Key == Script) continue;
            string actual = Patch.Hash(path);
            if (actual == item.Value || (item.Key == @"files\OTHCG.PAK" && actual == PreviousOth)) continue;
            throw new IOException(item.Key + " 与已验证的 v1.7.6 不匹配，请检查文件或其他补丁。");
        }
        if (Patch.IsCompatibleVariant(font)) return State.CustomFont;
        return font == Patch.After ? State.Ready : State.NeedsFont;
    }
}
