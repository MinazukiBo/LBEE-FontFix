using System;
using System.IO;
using System.Security.Cryptography;
using System.Linq;
using System.Collections.Generic;

internal static class Resources {
    internal const string VanillaFont = "520F9C0E22EDC176E6C62D3CB460CD2C81174E7091F50FB24A85996D4CF9BD9C";
    internal const string BaseVoice = "6FD88F5AC5B497C08A329533E400F0F3AF09E0FE2D9D15149FF460190E50A2BE";
    internal const string BaseExe = "047748C47AB636B5A97954688C9CB3D0EE68DE7960166EB427C4E00F6B3F172D";
    const string ChineseScript = "4FA34B6FD48ECCBAC5398C0F258853A7111626EE8609EA330F95B915CB53BE43";
    // Steam depot 635941, manifest 2520951571952686434. Only used to identify stock game data.
    const string SteamScriptSha1 = "93D8FB32703B6FEDA282EE410AC3E8B99933CAB6";
    internal const string PreviousOth = "95078B8FDA3EC55F149E335AEDCCE12477AAD11C71ACB996D27C5D188C2D6924";
    internal const string Voice = "files/VOICE0.PAK";
    internal const string Font = "files/FONT.PAK";
    internal const string Script = "files/SCRIPT.PAK";
    internal const string Backup = "files/LBEE_ZH_H_backup";
    internal static readonly Dictionary<string,string> Expected = new Dictionary<string,string> {
        {Script, Patch.Script},
        {"dsound.dll", "14227E93991A69D832CF268FCA9D2E2811E594F16168EFFF2C330F0595A8F95C"},
        {"files/BATTLE.PAK","C088F9948358EFFE3D8684C6E590F5E22AB1F70258611845CDDA6697DC0A2543"},
        {"files/GM.PAK","840F743EEE507DFD7D842D52A292D11572E315187CA5FF9679301DFF8CAB16E7"},
        {"files/OTHCG.PAK","02BF91FF952075F97C1C5D939B42FA8F79AE7B979C199EC3AD653E3003657143"},
        {"files/PARTS.PAK","12D6699C42BCD0D5F8F42EB6A80186BB06BBBFDA5F6EC407A400E321E99A7C66"},
        {"files/PT.PAK","A02552DDA12FB72B1260DAAD9E8DB29CE10A4EB0B2BCDEB2769D5CA2BA4A897A"},
        {"files/SYSCG.PAK","1327C527250E5E2048A0AAE44BA7CED65ADDA8FA1B2DA50B141FD7BD592A7A8E"},
        {"files/SYSCG2.PAK","FD8F281283DE8950A6FAFE7F22CCC911EAABD99A6A8B1C467683218DB0556FF0"},
        {"files/EVENTCG.PAK","EC590BA978405E8AC958E92C462554BBB4C080E256F6563BFE65C65175092104"},
        {Voice,"DAF69F66249E9AF391F103D03D34A2E2B00F08393F3DBCAA8A5F34DDD63B4907"}
    };

    internal const string Exe = "LITBUS_WIN32.exe", Dll = "dsound.dll", Oth = "files/OTHCG.PAK";
    // Steam depot 635941, manifest 2520951571952686434. SHA-1 identifies stock
    // inputs only. The transaction always records SHA-256, including these files.
    static readonly Dictionary<string,string> Steam = new Dictionary<string,string> {
        {Script, SteamScriptSha1}, {Font, VanillaFont}, {Voice, BaseVoice}, {Dll, "-"},
        {"files/BATTLE.PAK","05A0DD3E016C9CC48459E6FCA48EEC03BB6002E7"},
        {"files/GM.PAK","127DA7159DA01919338739256E5967012FED612B"},
        {Oth,"74D3D93E8C738D26DBD07F27A9142F6A0451387D"},
        {"files/PARTS.PAK","BE50B6122135DEF0A0D5DA3792474E404B22CBB7"},
        {"files/PT.PAK","8B640299463C8A73C0C37912C09B2D7CBE2D9216"},
        {"files/SYSCG.PAK","7FE6C0CFA0722E8CB8E13EB25777287238C53346"},
        {"files/SYSCG2.PAK","59E4B15DD8BEEAD614A8E327367B25D9F8ABF78F"},
        {"files/EVENTCG.PAK","CEEE971503E6FD0E0496D376A3977443659C902B"}
    };
    internal static readonly string[] Keys = Steam.Keys.OrderBy(k => k, StringComparer.Ordinal).ToArray();
    internal static bool JackFile(string k) {
        return k != Voice && k != "files/EVENTCG.PAK" && k != "files/SYSCG2.PAK";
    }
    internal static string[] Scope(Mode mode) {
        if (mode == Mode.Font) return new [] { Font };
        if (mode == Mode.Jack) return Keys.Where(JackFile).ToArray();
        if (mode == Mode.Full) return Keys;
        throw new InvalidDataException("无法识别这项操作。请重新选择。");
    }
    internal static string At(string root, string key) {
        return Path.Combine(root,key.Replace('/',Path.DirectorySeparatorChar));
    }
    // File.Exists alone treats inaccessible paths as absent. Reject links,
    // including linked ancestors, before reading or replacing any managed file.
    internal static bool Exists(string path) {
        string absolute = Path.GetFullPath(path);
        DirectoryInfo parent = Directory.GetParent(absolute);
        if (parent != null && !Exists(parent.FullName)) return false;
        try {
            var attrs = File.GetAttributes(absolute);
            if ((attrs & FileAttributes.ReparsePoint) != 0)
                throw new IOException("请使用文件或文件夹的实际路径。无法通过链接访问以下位置：" + path);
            return true;
        } catch (FileNotFoundException) { return false; }
          catch (DirectoryNotFoundException) { return false; }
    }
    internal static string Digest(string path) {
        return Exists(path) ? Patch.Hash(path) : "-";
    }
    internal static void Match(string path, string hash) {
        if (Digest(path) != hash) throw new IOException("文件缺失、版本不符或已被修改，请核对以下路径：" + path);
    }
    internal static void RequireExecutable(string game) {
        Match(At(game,Exe),BaseExe);
    }
    static void Stock(string path, string key, string actual) {
        string expected = Steam[key];
        if (expected.Length == 40 && actual != "-") {
            using (var input = File.OpenRead(path))
            using (var sha = SHA1.Create())
                actual = BitConverter.ToString(sha.ComputeHash(input)).Replace("-","");
        }
        if (actual != expected && key == Script)
            throw new IOException("无法识别剧情文件 SCRIPT.PAK。本工具仅支持 Steam 原版、Jack-Myth 2026.10.1 和 Oya4me v1.7.6。若已安装 Jack-Myth 2026.12.19，无需再修正排版。");
        if (actual != expected) throw new IOException("以下文件与 Steam 原版不符，请核对游戏目录和已装补丁：" + key);
    }
    internal static Snapshot Inspect(string game, Action<string,int> progress) {
        if (!Patch.Valid(game)) throw new IOException("请选择同时包含 LITBUS_WIN32.exe 和 files 的游戏文件夹。");
        RequireExecutable(game);
        var s = new Snapshot();
        string script;
        string scriptPath = At(game,Script);
        if (!Exists(scriptPath)) throw new IOException("找不到 files\\SCRIPT.PAK。请确认选中了完整的游戏目录。");
        using (var locked = File.OpenRead(scriptPath)) {
            script = Patch.Hash(scriptPath);
            if (script == Patch.Script) s.Kind = Kind.Full;
            else if (script == ChineseScript) s.Kind = Kind.Jack;
            else { Stock(scriptPath,Script,script); s.Kind = Kind.Steam; }
        }
        int i = 0;
        foreach (var k in Keys) {
            progress("正在检查 " + k, ++i * 100 / Keys.Length);
            string path = At(game,k);
            if (k == Script) { s.Hash[k] = script; continue; }
            if (s.Kind == Kind.Steam || (s.Kind == Kind.Jack && !JackFile(k))) {
                using (var locked = Exists(path) ? File.OpenRead(path) : null)
                    Stock(path,k,s.Hash[k] = Digest(path));
                continue;
            }
            string h = s.Hash[k] = Digest(path);
            if (k == Font) {
                if (h != Patch.Before && h != Patch.After && !Patch.IsCompatibleVariant(h))
                    throw new IOException("找不到兼容的中文字库 FONT.PAK。请核对已安装的汉化版本。");
            } else if (h != Expected[k] && !(k == Oth && h == PreviousOth))
                throw new IOException("以下文件与当前汉化版本不符，请检查是否混装了其他补丁：" + k);
        }
        return s;
    }
    // Only pinned hashes enter a new manifest. Never treat an observed
    // digest of an unverified staging file as the intended installation.
    internal static string Output(Mode mode,string root,string k) {
        string hash = Digest(At(root,k));
        if (k == Font) {
            if (hash == Patch.After) return hash;
        } else if (mode == Mode.Jack && k == Script) {
            if (hash == ChineseScript) return hash;
        } else if (hash == Expected[k] || (mode == Mode.Jack && k == Oth && hash == PreviousOth)) {
            return hash;
        }
        throw new IOException("以下文件未通过校验，本次安装已停止：" + k);
    }
}

internal enum Kind { Steam, Jack, Full }
internal enum Mode { Jack, Full, Font }
internal sealed class Snapshot {
    internal Kind Kind;
    internal readonly Dictionary<string,string> Hash = new Dictionary<string,string>();
    internal bool Fixed { get { return Hash[Resources.Font] == Patch.After; } }
    internal string Fingerprint {
        get { return string.Join(",",Resources.Keys.Select(k => Hash[k])); }
    }
    internal void RequireSame(string other) {
        if (Fingerprint != other) throw new IOException("游戏文件与上次记录不符，已停止操作。请检查游戏是否更新或安装过其他补丁。");
    }
    internal void Allow(Mode mode, string game) {
        if (mode == Mode.Font) {
            if (Kind == Kind.Steam) throw new IOException("Steam 原版没有中文字库。请选择“独立汉化”或“补全包汉化”。");
            if (Fixed) throw new IOException("排版已修正，无需再次操作。");
            return;
        }
        if (Kind == Kind.Full || (mode == Mode.Jack && Kind != Kind.Steam))
            throw new IOException("当前汉化不支持此操作。请核对已安装的版本，或先撤销上一次安装。");
        if (Resources.Exists(Resources.At(game,Resources.Backup)) ||
            Resources.Exists(Resources.At(game,Resources.Voice+".bak")) ||
            Resources.Exists(Resources.At(game,"files/template")))
            throw new IOException("发现旧版备份或模板，暂时无法安装汉化。请保留这些文件，先核对已安装的补丁版本。");
    }
}
