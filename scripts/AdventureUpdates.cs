using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Windows.Forms;

// One signed cumulative patch describes a complete target. Each file must come from
// either that patch or the built-in base, never from a previously installed patch.
internal sealed class AdventureUpdates
{
    internal const string PatchName = AdventureLauncher.Title + ".aipatch";
    static readonly UTF8Encoding Utf8 = new UTF8Encoding(false, true);
    readonly BackgroundWorker worker;
    readonly string baseId, baseRoot, cache, installed;
    readonly byte[] publicKey;
    readonly Manifest original;
    readonly ZipArchive embedded;

    sealed class Manifest
    {
        internal readonly Dictionary<string, string> Files =
            new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        internal readonly long Revision;
        internal readonly string Id;

        internal Manifest(byte[] bytes, string expectedBase)
        {
            using (var stream = new MemoryStream(bytes)) Id = AdventureLauncher.Hash(stream);
            using (var reader = new StringReader(Utf8.GetString(bytes)))
            {
                if (expectedBase != null)
                {
                    var header = (reader.ReadLine() ?? "").Split(' ');
                    long revision;
                    if (header.Length != 3 || header[0] != "AINIANG-1" || header[1] != expectedBase ||
                        !long.TryParse(header[2], NumberStyles.None, CultureInfo.InvariantCulture, out revision) ||
                        revision <= 0)
                        throw new InvalidDataException("补丁与当前游戏版本不匹配。");
                    Revision = revision;
                }
                string line;
                while ((line = reader.ReadLine()) != null)
                {
                    if (line.Length < 66 || line[64] != ' ') throw new InvalidDataException("文件清单格式错误。");
                    string name = line.Substring(65);
                    foreach (var part in name.Split('/'))
                        if (part.Length == 0 || part.EndsWith(".") || part.EndsWith(" ") ||
                            part.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0)
                            throw new InvalidDataException("游戏文件路径无效。");
                    if (Files.ContainsKey(name) || name == "Patch.txt" || name == "Patch.sig")
                        throw new InvalidDataException("游戏文件名重复。");
                    Files.Add(name, line.Substring(0, 64));
                }
                if (!Files.ContainsKey("Adventure.exe") || !Files.ContainsKey("UnityPlayer.dll") ||
                    !Files.ContainsKey("Adventure_Data/Managed/Assembly-CSharp.dll"))
                    throw new InvalidDataException("缺少游戏核心文件。");
            }
        }
    }

    static byte[] ReadSmall(Stream input, int limit)
    {
        using (input)
        using (var output = new MemoryStream())
        {
            byte[] buffer = new byte[8192];
            int count;
            while ((count = input.Read(buffer, 0, buffer.Length)) > 0)
            {
                if (output.Length + count > limit) throw new InvalidDataException("更新清单过大。");
                output.Write(buffer, 0, count);
            }
            return output.ToArray();
        }
    }

    AdventureUpdates(ZipArchive game, BackgroundWorker worker)
    {
        this.worker = worker;
        embedded = game;
        original = new Manifest(ReadSmall(AdventureLauncher.Resource("Files.txt"), 4194304), null);
        publicKey = ReadSmall(AdventureLauncher.Resource("PatchKey.bin"), 4096);
        baseId = original.Id;
        string local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        if (String.IsNullOrEmpty(local)) throw new IOException("未找到本地应用数据目录。");
        string parent = Path.Combine(local, "AINiangAdventure", "Win64");
        baseRoot = Path.Combine(parent, baseId.Substring(0, 16));
        using (var key = new MemoryStream(publicKey))
            cache = Path.Combine(parent, "Updates", baseId.Substring(0, 16) + "-" +
                                 AdventureLauncher.Hash(key).Substring(0, 12));
        installed = Path.Combine(cache, "Installed.aipatch");
    }

    Manifest ReadPatch(ZipArchive zip)
    {
        var index = zip.GetEntry("Patch.txt");
        var signature = zip.GetEntry("Patch.sig");
        if (index == null || signature == null) throw new InvalidDataException("补丁缺少版本清单或签名。");
        var bytes = ReadSmall(index.Open(), 4194304);
        var signed = ReadSmall(signature.Open(), 1024);
        using (var rsa = new RSACryptoServiceProvider(new CspParameters(24) {
            Flags = CspProviderFlags.CreateEphemeralKey }))
        {
            rsa.ImportCspBlob(publicKey);
            if (!rsa.VerifyData(bytes, "SHA256", signed))
                throw new InvalidDataException("补丁签名无效，请重新获取补丁。");
        }
        return new Manifest(bytes, baseId);
    }

    bool FromBase(string name, string expected)
    {
        string hash;
        return original.Files.TryGetValue(name, out hash) && hash == expected &&
               embedded.GetEntry(name) != null;
    }

    // Validate the entire selection before creating any files. Deletions are represented
    // by names missing from the new manifest and take effect in a fresh version folder.
    void ProcessFiles(Manifest plan, ZipArchive patch, string folder, string label)
    {
        bool checking = folder == null;
        long total = 0, ready = 0;
        int expectedEntries = patch == null ? 0 : 2;
        var files = new List<KeyValuePair<ZipArchiveEntry, string>>();
        foreach (var file in plan.Files)
        {
            bool changed = patch != null && !FromBase(file.Key, file.Value);
            var entry = (changed ? patch : embedded).GetEntry(file.Key);
            if (entry == null) throw new InvalidDataException("缺少游戏文件 " + file.Key);
            if (changed || patch == null) expectedEntries++;
            if (checking && patch != null && !changed) continue;
            files.Add(new KeyValuePair<ZipArchiveEntry, string>(entry, file.Value));
            total = checked(total + entry.Length);
        }
        if (expectedEntries != (patch ?? embedded).Entries.Count)
            throw new InvalidDataException("补丁文件与清单不一致。");
        int progress = -1;
        foreach (var item in files)
        {
            if (worker != null && worker.CancellationPending) throw new OperationCanceledException();
            var entry = item.Key;
            if (checking)
            {
                using (var input = entry.Open())
                    if (AdventureLauncher.Hash(input) != item.Value)
                        throw new InvalidDataException("文件校验失败 " + entry.FullName);
            }
            else
            {
                string path = Path.GetFullPath(Path.Combine(folder, entry.FullName));
                if (!path.StartsWith(folder + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase))
                    throw new InvalidDataException("游戏文件路径超出版本目录。");
                AdventureLauncher.Prepare(entry, path, item.Value, worker);
                ready += entry.Length;
                int percent = (int)(99 * ready / Math.Max(total, 1));
                if (worker != null && percent != progress) worker.ReportProgress(percent, label);
                progress = percent;
            }
        }
    }

    string Folder(Manifest plan)
    {
        return Path.Combine(cache, plan.Id.Substring(0, 20));
    }

    void Notify(string error)
    {
        if (worker == null) Console.Error.WriteLine(error);
        else MessageBox.Show(error, AdventureLauncher.Title, MessageBoxButtons.OK, MessageBoxIcon.Warning);
    }

    // The published patch is also the local commit record. Until a complete new game
    // has passed its checks the installed record and its runtime remain untouched.
    string Install(string source, Manifest previous)
    {
        using (var input = File.OpenRead(source))
        using (var zip = new ZipArchive(input, ZipArchiveMode.Read, true, Utf8))
        {
            var next = ReadPatch(zip);
            if (previous != null && next.Revision <= previous.Revision) return null;
            Directory.CreateDirectory(cache);
            string directory = Folder(next);
            string pending = Path.Combine(cache, "Pending.aipatch");
            bool committed = false;
            try
            {
                ProcessFiles(next, zip, directory, "正在安装游戏更新…");
                if (worker != null && worker.CancellationPending) throw new OperationCanceledException();
                input.Position = 0;
                using (var output = new FileStream(pending, FileMode.Create, FileAccess.Write, FileShare.None))
                {
                    input.CopyTo(output);
                    output.Flush(true);
                }
                // Windows may retain a short-lived handle after the previous read.
                for (int attempt = 0; ; attempt++)
                {
                    try
                    {
                        if (File.Exists(installed)) File.Replace(pending, installed, null);
                        else File.Move(pending, installed);
                        break;
                    }
                    catch (IOException)
                    {
                        if (attempt >= 5 || !File.Exists(pending)) throw;
                        Thread.Sleep(100 * (attempt + 1));
                    }
                }
                committed = true;
            }
            finally
            {
                if (!committed)
                {
                    if (File.Exists(pending)) File.Delete(pending);
                    RemoveRuntime(next);
                }
            }
            if (previous != null) RemoveRuntime(previous);
            return directory;
        }
    }

    // Only the signed file list in our version-specific cache is eligible for cleanup.
    // Never recursively delete a player directory or touch saves and unrelated files.
    void RemoveRuntime(Manifest plan)
    {
        string folder = Folder(plan);
        if (!Directory.Exists(folder)) return;
        try
        {
            if ((File.GetAttributes(folder) & FileAttributes.ReparsePoint) != 0) return;
            string player = Path.Combine(folder, "Adventure.exe");
            if (File.Exists(player)) File.Delete(player); // locked while this version runs
            var dirs = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (string name in plan.Files.Keys)
            {
                string file = Path.GetFullPath(Path.Combine(folder, name));
                if (!file.StartsWith(folder + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase)) continue;
                for (var dir = Path.GetDirectoryName(file); dir != folder; dir = Path.GetDirectoryName(dir))
                {
                    if (!Directory.Exists(dir)) continue;
                    if ((File.GetAttributes(dir) & FileAttributes.ReparsePoint) != 0) return;
                    dirs.Add(dir);
                }
                if (File.Exists(file)) File.Delete(file);
            }
            var ordered = new List<string>(dirs);
            ordered.Sort((a, b) => b.Length.CompareTo(a.Length));
            foreach (var dir in ordered) Directory.Delete(dir, false);
            Directory.Delete(folder, false);
        }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }
    }

    string SelectGame()
    {
        Manifest current = null;
        if (File.Exists(installed))
        {
            try
            {
                using (var input = File.OpenRead(installed))
                using (var zip = new ZipArchive(input, ZipArchiveMode.Read, false, Utf8))
                    current = ReadPatch(zip);
            }
            catch (Exception e) { Notify("无法读取本机更新，将重新检查游戏文件。\r\n" + e.Message); }
        }

        string source = Path.Combine(Path.GetDirectoryName(Assembly.GetExecutingAssembly().Location), PatchName);
        if (File.Exists(source))
        {
            try
            {
                string updated = Install(source, current);
                if (updated != null) return updated;
            }
            catch (OperationCanceledException) { throw; }
            catch (Exception e)
            {
                Notify("更新未安装，将启动原有版本。请移走补丁或重新获取。\r\n" + e.Message);
            }
        }
        if (current != null)
        {
            try
            {
                using (var input = File.OpenRead(installed))
                using (var zip = new ZipArchive(input, ZipArchiveMode.Read, false, Utf8))
                {
                    ProcessFiles(current, zip, Folder(current), "正在检查已更新的游戏…");
                    return Folder(current);
                }
            }
            catch (OperationCanceledException) { throw; }
            catch (Exception e) { Notify("本机更新文件无法使用，将启动基础版。\r\n" + e.Message); }
        }
        ProcessFiles(original, null, baseRoot, "正在准备游戏文件…");
        return baseRoot;
    }

    internal static string PrepareGame(string[] args, BackgroundWorker worker)
    {
        using (var payload = AdventureLauncher.Resource("Game.zip"))
        using (var zip = new ZipArchive(payload, ZipArchiveMode.Read, false, Utf8))
        {
            var app = new AdventureUpdates(zip, worker);
            if (worker == null && Array.IndexOf(args, "-verify-package") >= 0)
            {
                app.ProcessFiles(app.original, null, null, null);
                return null;
            }
            int check = Array.IndexOf(args, "-verify-patch");
            if (worker == null && check >= 0)
            {
                using (var input = File.OpenRead(args[check + 1]))
                using (var patch = new ZipArchive(input, ZipArchiveMode.Read, false, Utf8))
                    app.ProcessFiles(app.ReadPatch(patch), patch, null, null);
                return null;
            }

            using (var sync = new Mutex(false, @"Local\AINiangAdventure-" + app.baseId))
            {
                try
                {
                    if (!sync.WaitOne(TimeSpan.FromMinutes(2))) throw new IOException("其他启动器正在更新，请稍后重试。");
                }
                catch (AbandonedMutexException) { }
                try
                {
                    string root = app.SelectGame();
                    if (worker == null && Array.IndexOf(args, "-prepare-game") >= 0) return null;
                    if (worker != null) worker.ReportProgress(100);
                    return root;
                }
                finally { sync.ReleaseMutex(); }
            }
        }
    }
}
