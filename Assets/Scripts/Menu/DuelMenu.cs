using System;
using System.Collections;
using System.Text.RegularExpressions;
using ArenaDemo.Networking;
using Cd.Combat;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using static Cd.Duel.MenuCanvas;

namespace Cd.Duel
{
    [DefaultExecutionOrder(-150)]
    public sealed partial class DuelMenu : MonoBehaviour
    {
        public static DuelMenu Instance { get; private set; }
        public Texture2D titleArt, heroArt, versusArt, plazaArt, fishArt, storyArt;
        public Texture2D[] maps, faces;
        public Camera menuCamera;
        [SerializeField] AudioClip menuMusic;
        DuelMusic music;
        [SerializeField] DuelSoundBank sounds;
        AudioSource preview;
        static readonly string[] Scenes = { "SunsetShrine", "CyberSakura", "RomanColosseum", "AutumnGorge",
                                            "PeachWeir", "GlacierWatch" };
        static readonly string[] MapNames = { "神社庭院", "赛博竞技场", "罗马斗兽场", "秋日峡谷",
                                              "桃溪分水渠", "冰川观测站" };
        internal static int MapCount => Scenes.Length;
        // Room ID 0 is retired. Append new stages to preserve IDs and MainMenu.maps order.
        internal const int FirstMapId = 1;
        internal static bool SupportsMapId(int id) => id >= FirstMapId && id < FirstMapId + MapCount;
        internal bool Tutorial { get; private set; }
        static readonly string[] Names = { "克劳德", "大肥鱼" };
        enum Page { Title, Home, Friends, Connecting, Plaza, Select, Stage, Standby, Battle, Pause, Results, Options, Keys, Confirm, Story, Rank, Ladder, Queue, Pads, PadOptions }
        Page page, previous, optionsBack;
        MenuCanvas ui;
        DuelRoom room;
        internal CloudeDuel Battle { get; private set; }
        DuelMovement Table => room && room.Live ? room.Table : null;
        bool Online => room != null;
        bool InRoom => Table && room.Seated;
        int Seat => Online && !room.Host ? 1 : 0;
        internal bool Cpu, OnlineBattle;
        internal int[] Picks { get; } = new[] { 1, 0 };
        int map, seat, locked, menuIndex, pauseIndex, featured, storyIndex;
        int lastRevision;
        bool ranked;
        bool refresh, localLoad, loading, leaving, active, focusCode, wasConnected;
        float connectingSince, shownAt, loadProgress;
        string invite = "", message = "", stageName = "";
        DuelMovement.RoomFrame snapshot;
        Text status, codeText;
        RawImage loadBar;
        bool HasBattle => Battle != null;
        internal bool BlocksInput => page != Page.Battle || !active || leaving;

        void Awake()
        {
            Instance = this;
            ui = new MenuCanvas(transform);
            music = gameObject.AddComponent<DuelMusic>();
            preview = gameObject.AddComponent<AudioSource>();
            preview.playOnAwake = false;
            Application.runInBackground = true;
            Show(Page.Title);
            Render();
        }
        void OnDestroy()
        {
            if (typing != null) typing.onTextInput -= TypeCode;
            if (Instance == this) Instance = null;
            if (room) room.Close();
            directory?.Close();
            ui?.Dispose();
        }
        void Show(Page target, string hint = "")
        {
            if (target == Page.Rank || target == Page.Ladder || (target == Page.Results && ranked))
            {
                directory ??= new RankDirectory();
                directory.Connect();
            }
            else directory?.Close();
            page = target; refresh = true; message = hint; shownAt = Time.unscaledTime;
            focusCode = false;
            if (target != Page.Keys) fromOptions = false;
            if (target == Page.PadOptions) BeginPadSettings();
            if (target == Page.Results) resultIndex = FirstResult;
            if (target == Page.Confirm) confirmExit = false;
            if (target != Page.Friends) codePadOpen = false;
            // Consume a resume/rematch button here before the battle reads it as an attack.
            if (HasBattle) Battle.MenuBlocksInput = true;
            if (active && HasBattle)
                music.Play(Battle.BattleMusic, target == Page.Battle ? .64f : .25f);
            else
                music.Play(menuMusic, target == Page.Story ? .3f : .42f);
        }
        void Update()
        {
            WatchKeyboard();
            if (leaving) return;
            if (HasBattle && !BlocksInput) Battle.MenuBlocksInput = false;
            UpdateRankPage();
            if (leaving) return;
            // A peer can leave while we are still viewing the final score.
            if (!ranked || page != Page.Results)
            {
                if (room) SyncRoom();
                else if (ranked) EndRankConnection("已与排位房间断开连接。");
            }
            if (leaving) return;
            var k = Keyboard.current;
            if (!refresh && !HandleMenuInput(k) && k != null) HandleKeys(k);
            if (page == Page.Plaza && Table) UpdatePlaza(k);
            if (page == Page.Standby && loadBar)
            {
                loadBar.rectTransform.sizeDelta = new Vector2(Mathf.Max(1, loadProgress * 460), 7);
                if (status) status.text = loadProgress < 1 ? "加载场地   " + Mathf.RoundToInt(loadProgress * 100) + "%" :
                    Online && snapshot.Loaded != 3 ? "等待对方加载完成" : "双方就绪  ·  即将开战";
            }
            if (active && HasBattle && (page == Page.Battle || ranked && page != Page.Results) &&
                Battle.State.Phase == MatchPhase.MatchEnded && Battle.Finish > .8f)
            {
                if (ranked) ResolveRank(Battle.State.PlayerWins > Battle.State.RivalWins == (seat == 0));
                Show(Page.Results);
            }
            if (!ranked && Online && active && HasBattle && page == Page.Results && Battle.State.Phase == MatchPhase.Playing)
                Show(Page.Battle);
            if (refresh) Render();
        }

        void StartLocal(bool cpu)
        {
            ranked = false; Cpu = cpu; seat = locked = 0; map = Mathf.Clamp(map, 0, MapCount - 1);
            if (!cpu) { OpenSeats(); return; }
            LocalPads.Assign(MenuPad, null, true);
            Show(Page.Select);
        }
        void StartTutorial()
        {
            if (Online || HasBattle || loading || leaving) return;
            Tutorial = Cpu = true;
            LocalPads.Assign(MenuPad, null, true);
            ranked = false;
            Picks[0] = 1; Picks[1] = 0;
            map = Array.IndexOf(Scenes, "AutumnGorge");
            StartLoad();
        }
        internal void FinishTutorial() => Leave(Page.Home, "新手教学已完成，可以开始对战了。");
        internal void ConfigureBattle(CloudeDuel duel)
        {
            Battle = duel; duel.MenuBlocksInput = true;
            if (OnlineBattle && !leaving && room && room.Session) room.Session.Attach(duel);
        }
        void EnterBattle()
        {
            if (!Battle || active) return;
            if (ranked) { directory.Record.Begin(); directory.Save(); }
            active = true; menuCamera.enabled = false; Show(Page.Battle);
            Debug.Log("[RoomUI] battle " + stageName + " " + Names[Picks[0]] + " vs " + Names[Picks[1]]);
        }
        void StartLoad()
        {
            if (loading || HasBattle || leaving) return;
            OnlineBattle = Online; localLoad = !Online; stageName = Scenes[map]; loadProgress = 0;
            Show(Page.Standby);
            StartCoroutine(LoadStage());
        }
        IEnumerator LoadStage()
        {
            loading = true;
            int revision = snapshot.Revision;
            var op = SceneManager.LoadSceneAsync(stageName, LoadSceneMode.Additive);
            while (!op.isDone) { loadProgress = op.progress; yield return null; }
            var stage = SceneManager.GetSceneByName(stageName);
            if (!leaving && stage.isLoaded) SceneManager.SetActiveScene(stage);
            loadProgress = 1;
            float until = shownAt + (localLoad ? 1.65f : .65f);
            while (!leaving && Time.unscaledTime < until) yield return null;
            loading = false;
            if (leaving) yield break;
            if (!Battle) { Leave(Page.Home, "场景加载失败，请检查构建列表。"); yield break; }
            if (localLoad) EnterBattle();
            else if (Table && snapshot.Revision == revision) Table.Send(RoomOp.Loaded);
        }

        void Connect(bool plaza, bool host)
        {
            if (room || leaving) return;
            string token = Guid.NewGuid().ToString("N").Substring(0, 10);
            if (!host && !plaza)
            {
                var match = Regex.Match(invite.Trim().ToLowerInvariant(), @"^cn-([a-f0-9]{10})$");
                if (!match.Success) { Show(Page.Friends, "请输入 CN- 开头、后接 10 位编号的中国区房间码。"); focusCode = true; return; }
                token = match.Groups[1].Value;
            }
            ranked = false; Cpu = false; wasConnected = false; lastRevision = -1; positioned = false;
            LocalPads.Assign(MenuPad, null, true);
            connectingSince = Time.unscaledTime;
            room = new GameObject("Duel Room").AddComponent<DuelRoom>();
            room.Failed += OnFailed;
            Show(Page.Connecting, plaza ? "正在进入空岛广场" : host ? "正在创建好友房间" : "正在加入好友房间");
            room.Connect(plaza, host, token);
        }
        void OnFailed(string reason)
        {
            if (ranked)
            {
                if (!leaving && page == Page.Queue && room && room.RetrySearch && Time.unscaledTime-connectingSince < 175)
                {
                    room.Close();
                    FindRankRoom();
                    return;
                }
                if (!leaving && page != Page.Results) EndRankConnection(reason);
                return;
            }
            if (!leaving) Leave(room && room.Plaza ? Page.Home : Page.Friends, reason);
        }

        bool ReadRoomMap(int id)
        {
            if (!SupportsMapId(id))
            {
                OnFailed(ranked ? "匹配到不支持的场地，请重新匹配。" : "房间场地不可用，请房主更换地图后重新加入。");
                return false;
            }
            map = id - FirstMapId;
            return true;
        }

        void SyncRoom()
        {
            if (ranked) { SyncRank(); return; }
            if (!Table || string.IsNullOrEmpty(room.Code))
            {
                if (wasConnected || Time.unscaledTime - connectingSince > 75f)
                    OnFailed(wasConnected ? "已与房主断开连接。" : "中国区连接超时，请检查网络后重试。");
                return;
            }
            var r = Table.Room;
            if (r.Revision == 0) return;
            bool init = !wasConnected;
            wasConnected = true;
            bool wasSeated = snapshot.Guest != Fusion.PlayerRef.None;
            bool changed = init || r.Revision != lastRevision || r.Guest != snapshot.Guest ||
                r.P1 != snapshot.P1 || r.P2 != snapshot.P2 || r.Locked != snapshot.Locked || r.Phase != snapshot.Phase;
            lastRevision = r.Revision; snapshot = r;
            if (room.Plaza && (!InRoom || r.Guest == Fusion.PlayerRef.None))
            {
                if (page != Page.Plaza && (page != Page.Confirm || HasBattle))
                {
                    if (HasBattle || loading) Leave(Page.Plaza, "对方已离开对战台。", true);
                    else Show(Page.Plaza);
                }
                if (changed) refresh = true;
                return;
            }
            if (!InRoom || !ReadRoomMap(r.Map)) return;
            Picks[0] = r.P1; Picks[1] = r.P2; locked = r.Locked; seat = Seat;
            if (r.Phase == RoomPhase.Selecting)
            {
                if (HasBattle || loading)
                {
                    Leave(Page.Select, r.Guest == Fusion.PlayerRef.None ? "对方已离开，等待再次加入。" : "已返回房间。", true);
                    return;
                }
                if (page == Page.Connecting || page == Page.Plaza || init) Show(Page.Select);
                if (changed)
                {
                    if (!init) message = wasSeated && r.Guest == Fusion.PlayerRef.None ? "对方已离开，原房间码仍有效。" : "";
                    refresh = true;
                }
            }
            else if (r.Phase == RoomPhase.Loading) StartLoad();
            else if (r.Phase == RoomPhase.Fighting && !active && !loading) EnterBattle();
        }

        void Leave(Page to, string hint = "", bool keep = false)
        {
            if (leaving) return;
            leaving = true; active = false;
            if (Battle) Battle.MenuBlocksInput = true;
            if (room && room.Session) room.Session.Attach(null);
            if (!keep && room)
            {
                room.Failed -= OnFailed; room.Close(); room = null;
            }
            StartCoroutine(Unload(to, hint, keep));
        }
        IEnumerator Unload(Page to, string hint, bool keep)
        {
            while (loading) yield return null;
            SceneManager.SetActiveScene(gameObject.scene);
            menuCamera.enabled = true;
            if (!string.IsNullOrEmpty(stageName))
            {
                var sc = SceneManager.GetSceneByName(stageName);
                if (sc.IsValid() && sc.isLoaded) yield return SceneManager.UnloadSceneAsync(sc);
            }
            stageName = ""; Battle = null; OnlineBattle = Tutorial = ranked = false; leaving = false; locked = seat = 0;
            if (keep && !Table) { if (room) room.Close(); room = null; to = Page.Home; hint = "房间已断开。"; }
            Show(to, hint);
        }
        void Pause()
        {
            if (!Online && Battle && Battle.WaitingForPad) return;
            pauseIndex = 0; Show(Page.Pause);
            if (Online) room.Session.ClearMenuInput();
            else Battle.PauseLocal(true);
        }
        void Resume()
        {
            if (!Online) Battle.PauseLocal(false);
            else if (room.Session) room.Session.ClearMenuInput();
            Show(Page.Battle);
        }
        void ExitPrompt() { previous = page; Show(Page.Confirm); }
        void ReturnToSelect()
        {
            if (ranked) { Leave(Page.Rank, rankReport); return; }
            if (Online) Table.Send(RoomOp.Return);
            else Leave(Page.Select);
        }
        void Rematch()
        {
            if (ranked) { QueueAgain(); return; }
            if (Online) { if (room.Host) room.Session.RequestRematch(); }
            else { Battle.Restart(); Show(Page.Battle); }
        }
        void Back()
        {
            switch (page)
            {
                case Page.Queue: Leave(Page.Rank,"已取消匹配，积分不变。"); break;
                case Page.Ladder: Show(Page.Rank); break;
                case Page.Home: Show(Page.Title); break;
                case Page.Title: break;
                case Page.Connecting: Leave(room && room.Plaza ? Page.Home : Page.Friends); break;
                case Page.Keys: if (fromOptions) { fromOptions = false; Show(Page.Options); } else Show(optionsBack); break;
                case Page.PadOptions: Show(Page.Options); break;
                case Page.Pads: Show(Page.Home); break;
                case Page.Options: Show(optionsBack); break;
                case Page.Stage: Show(Page.Select); break;
                case Page.Battle: Pause(); break;
                case Page.Pause: Resume(); break;
                case Page.Results: ReturnToSelect(); break;
                case Page.Standby: if (Online) ExitPrompt(); else Leave(Page.Select); break;
                case Page.Plaza: ExitPrompt(); break;
                case Page.Select:
                    if (Online && room.Plaza) Table.Send(RoomOp.Stand);
                    else if (Online) ExitPrompt();
                    else if (!Cpu) OpenSeats(restore:true);
                    else Show(Page.Home);
                    break;
                case Page.Confirm: Show(previous); break;
                default: Show(Page.Home); break;
            }
        }
    }
}
