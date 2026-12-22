using System;
using System.ComponentModel;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.IO.Compression;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using System.Windows.Forms;

[assembly: AssemblyTitle("AI娘的奇妙冒险")]
[assembly: AssemblyDescription("游戏启动器 · Windows x64")]
[assembly: AssemblyProduct("AI娘的奇妙冒险")]
[assembly: AssemblyVersion("1.1.0.0")]

internal static class AdventureLauncher
{
    internal const string Title = "AI娘的奇妙冒险";

    [STAThread]
    static int Main(string[] args)
    {
        bool batch = Array.IndexOf(args, "-batchmode") >= 0;
        try
        {
            if (batch) { Launch(args, null); return 0; }
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            using (var window = new StartWindow(args))
            {
                Application.Run(window);
                return window.Result;
            }
        }
        catch (Exception error)
        {
            if (!batch) ShowError(error);
            else Console.Error.WriteLine(error);
            return 1;
        }
    }

    internal static void ShowError(Exception error)
    {
        MessageBox.Show("游戏启动失败，请检查系统盘剩余空间与文件完整性。\r\n\r\n" +
            error.Message, Title, MessageBoxButtons.OK, MessageBoxIcon.Error);
    }

    internal static Stream Resource(string name)
    {
        var stream = Assembly.GetExecutingAssembly().GetManifestResourceStream(name);
        if (stream == null) throw new InvalidDataException("缺少游戏资源 " + name);
        return stream;
    }

    internal static string Hash(Stream input)
    {
        using (var sha = new SHA256Cng())
            return BitConverter.ToString(sha.ComputeHash(input)).Replace("-", "");
    }

    static bool Matches(string path, long length, string expected)
    {
        var file = new FileInfo(path);
        if (!file.Exists || file.Length != length) return false;
        using (var input = File.OpenRead(path)) return Hash(input) == expected;
    }

    // Publish only complete files. A second launch can reuse any files already verified.
    internal static void Prepare(ZipArchiveEntry entry, string path, string expected, BackgroundWorker worker)
    {
        if (Matches(path, entry.Length, expected)) return;
        Directory.CreateDirectory(Path.GetDirectoryName(path));
        string pending = path + "." + Guid.NewGuid().ToString("N") + ".part";
        try
        {
            using (var input = entry.Open())
            using (var output = new FileStream(pending, FileMode.CreateNew, FileAccess.Write, FileShare.None))
            {
                byte[] buffer = new byte[131072];
                int count;
                long remaining = entry.Length;
                while ((count = input.Read(buffer, 0, buffer.Length)) != 0)
                {
                    if (worker != null && worker.CancellationPending) throw new OperationCanceledException();
                    if ((remaining -= count) < 0) throw new InvalidDataException("游戏文件长度不符。");
                    output.Write(buffer, 0, count);
                }
            }
            if (!Matches(pending, entry.Length, expected))
                throw new InvalidDataException("请重新获取完整的游戏 EXE。\r\n" + entry.FullName);
            try
            {
                if (File.Exists(path)) File.Replace(pending, path, null);
                else File.Move(pending, path);
            }
            catch (IOException) { if (!Matches(path, entry.Length, expected)) throw; }
        }
        finally { if (File.Exists(pending)) File.Delete(pending); }
    }

    internal static void Launch(string[] args, BackgroundWorker worker)
    {
        string root = AdventureUpdates.PrepareGame(args, worker);
        if (root == null) return;
        if (worker != null && worker.CancellationPending) throw new OperationCanceledException();
        var info = new ProcessStartInfo(Path.Combine(root, "Adventure.exe"));
        info.WorkingDirectory = root;
        info.UseShellExecute = false;
        info.Arguments = String.Join(" ", Array.ConvertAll(args, Quote));
        if (worker == null) info.WindowStyle = ProcessWindowStyle.Hidden;
        using (var game = Process.Start(info))
            if (game == null) throw new IOException("无法启动 Adventure.exe。");
    }

    // Keep Unity command-line arguments intact even for paths containing spaces.
    static string Quote(string value)
    {
        var text = new StringBuilder("\"");
        int slashes = 0;
        foreach (char c in value)
        {
            if (c == '\\') { slashes++; continue; }
            text.Append('\\', c == '"' ? slashes * 2 + 1 : slashes);
            text.Append(c);
            slashes = 0;
        }
        return text.Append('\\', slashes * 2).Append('"').ToString();
    }
}

internal sealed class StartWindow : Form
{
    readonly BackgroundWorker worker = new BackgroundWorker();
    readonly Image art;
    int progress;
    string status = "正在检查游戏版本…";
    public int Result { get; private set; }

    internal StartWindow(string[] args)
    {
        Text = AdventureLauncher.Title;
        StartPosition = FormStartPosition.CenterScreen;
        FormBorderStyle = FormBorderStyle.FixedSingle;
        MaximizeBox = false;
        BackColor = Color.FromArgb(8, 23, 44);
        ClientSize = new Size(540, 276);
        DoubleBuffered = true;
        Font = new Font("Microsoft YaHei UI", 10);
        Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath);
        using (var stream = AdventureLauncher.Resource("Title.png"))
        using (var image = Image.FromStream(stream)) art = new Bitmap(image);
        worker.WorkerReportsProgress = true;
        worker.WorkerSupportsCancellation = true;
        worker.DoWork += delegate(object sender, DoWorkEventArgs e)
        {
            try { AdventureLauncher.Launch(args, worker); }
            catch (OperationCanceledException) { e.Cancel = true; }
        };
        worker.ProgressChanged += delegate(object sender, ProgressChangedEventArgs e)
        {
            progress = e.ProgressPercentage;
            if (e.UserState is string) status = (string)e.UserState;
            Invalidate();
        };
        worker.RunWorkerCompleted += delegate(object sender, RunWorkerCompletedEventArgs e)
        {
            if (e.Error != null) { Result = 1; AdventureLauncher.ShowError(e.Error); }
            Close();
        };
        Shown += delegate { worker.RunWorkerAsync(); };
        FormClosing += delegate(object sender, FormClosingEventArgs e)
        {
            if (worker.IsBusy) { worker.CancelAsync(); e.Cancel = true; }
        };
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        var g = e.Graphics;
        g.InterpolationMode = System.Drawing.Drawing2D.InterpolationMode.HighQualityBicubic;
        g.DrawImage(art, new Rectangle(0, 0, 540, 198), 0, 0, art.Width, art.Height * .65f, GraphicsUnit.Pixel);
        const TextFormatFlags align = TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine;
        var gold = Color.FromArgb(244, 205, 130);
        TextRenderer.DrawText(g, progress == 100 ? "正在启动游戏…" : status,
            Font, new Rectangle(20, 205, 400, 34), Color.White, align);
        TextRenderer.DrawText(g, progress + "%", Font, new Rectangle(408, 205, 112, 34), gold,
            align | TextFormatFlags.Right);
        using (var rail = new SolidBrush(Color.FromArgb(35, 62, 92)))
        using (var bar = new SolidBrush(gold))
        {
            g.FillRectangle(rail, 23, 246, 494, 5);
            g.FillRectangle(bar, 23, 246, 494 * progress / 100, 5);
        }
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing) { if (art != null) art.Dispose(); worker.Dispose(); }
        base.Dispose(disposing);
    }
}
