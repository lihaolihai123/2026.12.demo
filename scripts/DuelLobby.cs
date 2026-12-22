using System;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using System.Windows.Forms;

// This launcher runs beside the Windows player. Neither machine needs Unity Editor.
public sealed class DuelPeer
{
    readonly string token;
    readonly bool host;
    readonly string log;
    readonly Process player;
    readonly Stopwatch elapsed = Stopwatch.StartNew();
    public string Code { get; private set; }
    public bool Connected { get; private set; }
    public bool Exited { get { return player.HasExited; } }
    public string LogPath { get { return log; } }

    public DuelPeer(string folder, string invite, bool test)
    {
        host = invite == null;
        if (host)
        {
            token = Guid.NewGuid().ToString("N").Substring(0, 10);
        }
        else
        {
            var match = Regex.Match(invite.Trim().ToLowerInvariant(), @"\Acn-([0-9a-f]{10})\z");
            if (!match.Success) throw new ArgumentException("仅支持中国大陆区。请粘贴以 CN- 开头、后接 10 位编号的房间码。");
            token = match.Groups[1].Value;
        }
        var file = Path.Combine(folder, "DuelCombo2.exe");
        if (!File.Exists(file) || !Directory.Exists(Path.Combine(folder, "DuelCombo2_Data")))
            throw new FileNotFoundException("请先完整解压游戏，再从解压目录启动。");
        string logs = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "DuelCombo2", "Logs");
        Directory.CreateDirectory(logs);
        log = Path.Combine(logs, Guid.NewGuid().ToString("N") + ".log");
        string flags = "-duelOnline -networkRoom Combo2-" + token +
            (host ? " -networkHost" : "") +
            " -networkRegion cn" +
            " -logFile \"" + log + "\"" +
            (test ? " -batchmode -nographics -combatProbe" : " -screen-fullscreen 0 -screen-width 1152 -screen-height 648");
        player = Process.Start(new ProcessStartInfo(file, flags) {
            WorkingDirectory = folder, UseShellExecute = false, CreateNoWindow = test,
            WindowStyle = test ? ProcessWindowStyle.Hidden : ProcessWindowStyle.Normal
        });
    }

    public string Poll()
    {
        if (Exited) return "游戏已关闭，可以再开一局。";
        string text = "";
        if (File.Exists(log))
        {
            using (var stream = new FileStream(log, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
            using (var reader = new StreamReader(stream, Encoding.UTF8))
                text = reader.ReadToEnd();
        }
        var failure = Regex.Match(text, @"Fusion 启动失败：(\w+)");
        if (failure.Success && failure.Groups[1].Value == "PhotonCloudTimeout")
            return "连接中国大陆区超时。请检查网络，关闭游戏窗口后重试。";
        if (failure.Success)
            return "连接失败 (" + failure.Groups[1].Value + ")。请关闭游戏窗口，核对房间码后重试。";
        if (text.Contains("[Duel] disconnected"))
            return "连接已断开。请关闭游戏窗口后重新连接。";
        if (Code == null)
        {
            string role = host ? "Host" : "Client";
            var ready = Regex.Match(text, @"\[Room\] " + role + " ready room=Combo2-" + token + @" region=(\S+)");
            if (ready.Success)
            {
                if (!string.Equals(ready.Groups[1].Value, "cn", StringComparison.OrdinalIgnoreCase))
                    return "未连接到中国大陆区。请关闭游戏窗口，检查游戏版本后重试。";
                if (host && text.Contains("rate=60 role=P1"))
                    Code = "CN-" + token.ToUpperInvariant();
            }
        }
        Connected = text.LastIndexOf("[Duel] playing=True", StringComparison.Ordinal) >
            text.LastIndexOf("[Duel] playing=False", StringComparison.Ordinal);
        if (Connected) return host ? "你是 P1。先赢两局获胜，整场结束后按 R 再战。" : "你是 P2。先赢两局获胜，整场结束后由房主按 R 再战。";
        if (Code != null) return "房间已创建。点击复制，把房间码发给朋友，保持游戏窗口开启。";
        if (elapsed.Elapsed.TotalSeconds > 75) return "连接超时。请检查网络，关闭游戏窗口后重试。";
        return host ? "正在创建房间，请稍候…" : "正在加入房间，请稍候…";
    }

    public void CloseTestPlayer()
    {
        if (!Exited && player.StartInfo.CreateNoWindow) { player.Kill(); player.WaitForExit(5000); }
    }
}

internal sealed class DuelLobby : Form
{
    readonly TextBox code = new TextBox();
    readonly Button create = new Button(), join = new Button(), copy = new Button();
    readonly Label status = new Label();
    readonly Timer timer = new Timer { Interval = 600 };
    DuelPeer peer;
    bool host;
    static readonly Color Ink = Color.FromArgb(21, 27, 40);
    static readonly Color Gold = Color.FromArgb(255, 202, 85);

    [STAThread]
    static void Main()
    {
        Application.EnableVisualStyles();
        Application.SetCompatibleTextRenderingDefault(false);
        Application.Run(new DuelLobby());
    }

    void Place(Control c, int x, int y, int w, int h, string caption, int size, Color color)
    {
        c.Text = caption;
        c.ForeColor = color;
        c.Font = new Font("Microsoft YaHei UI", size, FontStyle.Regular, GraphicsUnit.Pixel);
        c.SetBounds(x, y, w, h);
        Controls.Add(c);
    }

    void ActionButton(Button b, int x, int y, int w, string caption, Color bg, Action click)
    {
        b.FlatStyle = FlatStyle.Flat;
        b.FlatAppearance.BorderSize = 0;
        b.BackColor = bg;
        b.Cursor = Cursors.Hand;
        Place(b, x, y, w, 44, caption, 16, Ink);
        b.Click += delegate { click(); };
    }

    DuelLobby()
    {
        Text = "镜像对决 · 双人连招 2";
        FormBorderStyle = FormBorderStyle.FixedSingle;
        MaximizeBox = false;
        StartPosition = FormStartPosition.CenterScreen;
        AutoScaleMode = AutoScaleMode.Dpi;
        ClientSize = new Size(536, 444);
        BackColor = Ink;
        Place(new Label(), 26, 20, 490, 46, "镜像对决   /   双人连招 2", 25, Color.White);
        Place(new Label(), 28, 73, 245, 28, "朋友粘贴完整房间码后加入。", 15, Color.LightSteelBlue);
        Place(new Label(), 368, 73, 140, 28, "中国大陆区 CN", 15, Color.LightSteelBlue);
        code.BorderStyle = BorderStyle.FixedSingle;
        code.MaxLength = 48;
        code.BackColor = Color.WhiteSmoke;
        Place(code, 28, 112, 350, 42, "", 23, Ink);
        ActionButton(copy, 388, 108, 120, "复制房间码", Color.LightSteelBlue, CopyCode);
        copy.Enabled = false;
        ActionButton(create, 28, 173, 233, "创建房间   P1", Gold, delegate { Launch(true); });
        ActionButton(join, 275, 173, 233, "加入房间   P2", Color.LightSkyBlue, delegate { Launch(false); });
        Place(status, 28, 238, 481, 55, "双方请使用同一版本。房主退出后房间会关闭。", 15, Color.White);
        Place(new Label(), 28, 295, 480, 32, "A / D  移动      W  跳跃      S  下蹲      H  格挡      E  突破", 16, Gold);
        Place(new Label(), 28, 333, 488, 42, "J 刺拳    K 正踢    U 重直拳    I 回旋踢    空格 脉冲", 16, Gold);
        Place(new Label(), 28, 380, 490, 42, "连招   J J U    /    J K I    /    J J K I    /    J K U 空格", 16, Color.LightSkyBlue);
        timer.Tick += delegate { RefreshRoom(); };
    }

    void Launch(bool asHost)
    {
        try
        {
            host = asHost;
            peer = new DuelPeer(AppDomain.CurrentDomain.BaseDirectory, host ? null : code.Text, false);
            if (host) code.Clear();
            create.Enabled = join.Enabled = false;
            code.ReadOnly = true;
            timer.Start();
            RefreshRoom();
        }
        catch (Exception e) { status.Text = e.Message; }
    }

    void RefreshRoom()
    {
        try
        {
            status.Text = peer.Poll();
            if (peer.Exited)
            {
                timer.Stop();
                copy.Enabled = code.ReadOnly = false;
                create.Enabled = join.Enabled = true;
                if (host) code.Clear();
            }
            else if (host && peer.Code != null && !copy.Enabled)
            {
                code.Text = peer.Code;
                copy.Enabled = true;
                Activate();
            }
        }
        catch (IOException) { /* Retry on the next tick while Unity opens its log. */ }
    }

    void CopyCode()
    {
        try { Clipboard.SetText(code.Text); }
        catch (System.Runtime.InteropServices.ExternalException) { code.SelectAll(); code.Focus(); }
    }
}
