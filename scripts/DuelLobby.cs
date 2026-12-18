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
        : this(folder, invite, test, "") { }

    public DuelPeer(string folder, string invite, bool test, string hostRegion)
    {
        host = invite == null;
        string region = "";
        if (host)
        {
            if (hostRegion != "" && hostRegion != "asia" && hostRegion != "uae")
                throw new ArgumentException("请选择列表中的房主区域。");
            region = hostRegion;
            token = Guid.NewGuid().ToString("N").Substring(0, 10);
        }
        else
        {
            var match = Regex.Match(invite.Trim().ToLowerInvariant(), @"\A([a-z0-9][a-z0-9-]{0,19})-([0-9a-f]{10})\z");
            if (!match.Success) throw new ArgumentException("请粘贴完整房间码，包含区域、短横线和 10 位编号。");
            region = match.Groups[1].Value;
            token = match.Groups[2].Value;
        }
        var file = Path.Combine(folder, "DuelCombo2.exe");
        if (!File.Exists(file) || !Directory.Exists(Path.Combine(folder, "DuelCombo2_Data")))
            throw new FileNotFoundException("请先完整解压游戏，再从解压目录启动。");
        string logs = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "DuelCombo2", "Logs");
        Directory.CreateDirectory(logs);
        log = Path.Combine(logs, Guid.NewGuid().ToString("N") + ".log");
        string flags = "-duelOnline -networkRoom Combo2-" + token +
            (host ? " -networkHost" : "") +
            (region.Length == 0 ? "" : " -networkRegion " + region) +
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
            return host ? "连接超时。请关闭游戏窗口，切换房主区域后重试。" :
                "连接超时。请关闭游戏窗口后重试，或请房主换区域重新建房。";
        if (failure.Success)
            return "连接失败 (" + failure.Groups[1].Value + ")。请关闭游戏窗口，核对房间码后重试。";
        if (text.Contains("[Duel] disconnected"))
            return "连接已断开。请关闭游戏窗口后重新连接。";
        if (host && Code == null && text.Contains("rate=60 role=P1"))
        {
            var ready = Regex.Match(text, @"\[Room\] Host ready room=Combo2-" + token + @" region=([a-zA-Z0-9-]+)");
            if (ready.Success) Code = (ready.Groups[1].Value + "-" + token).ToUpperInvariant();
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
    readonly ComboBox region = new ComboBox();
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
        Place(new Label(), 277, 73, 100, 28, "房主区域", 15, Color.LightSteelBlue);
        region.DropDownStyle = ComboBoxStyle.DropDownList;
        Place(region, 368, 70, 140, 28, "", 15, Ink);
        region.Items.AddRange(new object[] { "自动", "亚洲 ASIA", "阿联酋 UAE" });
        region.SelectedIndex = 0;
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
            string selected = region.SelectedIndex == 1 ? "asia" : region.SelectedIndex == 2 ? "uae" : "";
            peer = new DuelPeer(AppDomain.CurrentDomain.BaseDirectory, host ? null : code.Text, false, selected);
            if (host) code.Clear();
            region.Enabled = create.Enabled = join.Enabled = false;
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
                region.Enabled = create.Enabled = join.Enabled = true;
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
