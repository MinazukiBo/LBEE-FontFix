using System;
using System.IO;
using System.Reflection;
using System.Diagnostics;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using System.Security.Cryptography;
using Microsoft.Win32;

internal static class Patch {
    internal const string Before = "3FFF3BB234B3954FB6A4F78CB12CAA8955326AA5B83E296E3292C447ADDFCD04";
    internal const string After = "2E0C007A52DF65461A51A8D9E0307943D451C5C5FEA5B981DAD4926B7954655D";
    internal static bool IsCompatibleVariant(string hash) {
        return hash == "964D3DD5FCC45AFF84523A3BBE4FD66B74DA2D8C8D7A75344387E1EAF570B11A" ||
               hash == "9F7669A57A95DDFE79D659E560B13F29237BCCEB51858843C86B86BC90F4844B";
    }
    internal const string Script = "96EAC18C730013299994CB88B35A3F6AD36633670A72AC2A4BDA8A99F81D7CFF";
    internal const string Setup = "LBEE_Uncensored_Patch_v1.7.6_setup.exe";
    internal const string SetupHash = "570064BA249594A96495995AD65F0F6D08BEA40348B4B06F920EC1082E5AC4C6";
    internal const string Url = "https://github.com/suixin0306-crypto/LBEE-Uncensored-Patch/releases/download/v1.7.6/" + Setup;

    internal static string Hash(string file) {
        using (var input = new FileStream(file,FileMode.Open,FileAccess.Read,FileShare.Read,1048576,FileOptions.SequentialScan))
        using (var sha = SHA256.Create())
            return BitConverter.ToString(sha.ComputeHash(input)).Replace("-", "");
    }

    internal static bool Valid(string game) {
        return !String.IsNullOrEmpty(game) && File.Exists(Path.Combine(game, "LITBUS_WIN32.exe")) &&
               Directory.Exists(Path.Combine(game, "files"));
    }

    internal static string Detect() {
        var paths = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        string steam = Registry.GetValue(@"HKEY_CURRENT_USER\Software\Valve\Steam", "SteamPath", null) as string;
        if (String.IsNullOrWhiteSpace(steam))
            steam = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86), "Steam");
        var libraries = new List<string> {steam};
        var config = Path.Combine(steam, @"steamapps\libraryfolders.vdf");
        if (File.Exists(config)) {
            foreach (string line in File.ReadLines(config)) {
                var match = Regex.Match(line, "^\\s*\"path\"\\s+\"([^\"]+)\"");
                if (match.Success) libraries.Add(match.Groups[1].Value.Replace(@"\\", @"\"));
            }
        }
        foreach (string root in libraries) {
            if (!Directory.Exists(root)) continue;
            var path = Path.Combine(root, @"steamapps\common\Little Busters! English Edition");
            if (Valid(path)) paths.Add(Path.GetFullPath(path));
        }
        if (paths.Count == 1) foreach (string path in paths) return path;
        return "";
    }

    internal static void RequireClosed() {
        if (Process.GetProcessesByName("LITBUS_WIN32").Length > 0)
            throw new IOException("请先退出游戏，再重试。");
    }

    // Only edit a staged copy. Undo always restores the actual saved bytes.
    internal static void Align(string file) {
        string source = Resources.Digest(file);
        if (source != Before && !IsCompatibleVariant(source))
            throw new IOException("字库版本不受支持。请核对已安装的汉化版本。");
        byte[] bytes = File.ReadAllBytes(file);
        int last = -1, changes = 0;
        using (var reader = new StreamReader(Assembly.GetExecutingAssembly().GetManifestResourceStream("offsets.csv"))) {
            reader.ReadLine();
            while (!reader.EndOfStream) {
                var fields = reader.ReadLine().Split(',');
                int pos = int.Parse(fields[0]), shift = int.Parse(fields[1]);
                if (pos <= last || pos >= bytes.Length || shift < -1 || shift > 2)
                    throw new InvalidDataException("工具中的排版数据有误，已停止修正。请重新下载本工具。");
                // Absolute Y values, including zero for baseline alignment.
                bytes[pos] = unchecked((byte)shift);
                last = pos;
                changes++;
            }
        }
        if (changes != 2934) throw new InvalidDataException("工具中的排版数据不完整，已停止修正。请重新下载本工具。");
        // Do not write through a link substituted for the staged input.
        string output = file + ".aligned";
        Resources.Match(output,"-");
        using (var stream = new FileStream(output,FileMode.CreateNew,FileAccess.Write))
            stream.Write(bytes,0,bytes.Length);
        Resources.Match(output,After);
        Resources.Match(file,source);
        File.Replace(output,file,null);
        Resources.Match(file,After);
    }
}
