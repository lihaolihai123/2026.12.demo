using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Fusion;
using Fusion.Photon.Realtime;
using UnityEngine;
using Cd.Duel;
using Cd.Combat;

namespace ArenaDemo.Networking
{
    internal static class ChinaCloud
    {
        public const string Region = "cn";

        public static FusionAppSettings Settings()
        {
            // Keep the activated Fusion AppId in the project's PhotonAppSettings asset.
            var settings = PhotonAppSettings.Global.AppSettings.GetCopy();
            settings.UseNameServer = true;
            settings.Server = "ns.photonengine.cn";
            settings.FixedRegion = Region;
            // Both peers must support the same stage IDs, including the two seasonal arenas.
            settings.AppVersion = "Duel-Rollback-6";
            return settings;
        }

        public static bool InRegion(NetworkRunner runner) =>
            string.Equals(runner.SessionInfo.Region, Region, StringComparison.OrdinalIgnoreCase);
    }

    // One runner stays in the menu scene. Only the two seated players load an arena.
    public sealed class DuelRoom : MonoBehaviour
    {
        public bool Plaza { get; private set; }
        public bool Ranked { get; private set; }
        internal RankCard LocalCard, Opponent;
        internal int RankedPick;
        internal bool OpponentConceded;
        internal bool RetrySearch { get; private set; }
        internal const string RankVersion = "Duel-CN-Ranked-S1-v4";

        internal void FindMatch(RankCard card, int character)
        {
            Ranked = true;
            LocalCard = card;
            RankedPick = character;
            Connect(false,false,null);
        }
        public NetworkRunner Runner { get; private set; }
        public DuelMovement Table { get; internal set; }
        public DuelMovementSession Session { get; private set; }
        public string Code { get; private set; }
        public bool Host => Runner && Runner.IsRunning && Runner.IsServer;
        public bool Live => Table && Table.Object && Table.Object.IsValid;
        public bool Seated => Live && (Host || Table.Room.Guest == Runner.LocalPlayer);
        public event Action<string> Failed;
        bool closing, reported;
        CancellationTokenSource connecting;
        Task<StartGameResult> startup;

        // Concurrent first arrivals choose the same free table. Keep closed matches
        // listed in this isolated lobby so their names are reserved until shutdown.
        async Task<StartGameResult> StartRanked(StartGameArgs args, FusionFightingInputBridge bridge)
        {
            var token = args.StartGameCancellationToken;
            var listing = new TaskCompletionSource<List<SessionInfo>>(TaskCreationOptions.RunContinuationsAsynchronously);
            void OnList(List<SessionInfo> rooms) => listing.TrySetResult(new List<SessionInfo>(rooms));
            bridge.SessionsChanged += OnList;
            try
            {
                var joined = await Runner.JoinSessionLobby(SessionLobby.Custom, args.CustomLobbyName,
                    null, args.CustomPhotonAppSettings, token);
                if (!joined.Ok) return joined;
                await Task.WhenAny(listing.Task, Task.Delay(2500,token));
                token.ThrowIfCancellationRequested();
                var used = new HashSet<string>();
                string open = null;
                if (listing.Task.IsCompleted)
                {
                    foreach (var session in await listing.Task)
                    {
                        if (!session.Name.StartsWith("S1-",StringComparison.Ordinal)) continue;
                        used.Add(session.Name);
                        if (session.IsOpen == true && session.PlayerCount < 2 &&
                            (open == null || string.CompareOrdinal(session.Name,open)<0)) open = session.Name;
                    }
                }
                int slot = 0;
                while (used.Contains("S1-"+slot)) slot++;
                args.SessionName = open ?? "S1-"+slot;
            }
            finally { bridge.SessionsChanged -= OnList; }
            return await Runner.StartGame(args);
        }

        public async void Connect(bool plaza, bool create, string token)
        {
            Plaza = plaza;
            Application.runInBackground = true;
            try
            {
                Runner = gameObject.AddComponent<NetworkRunner>();
                Runner.ProvideInput = true;
                var bridge = gameObject.AddComponent<FusionFightingInputBridge>();
                bridge.BindRunner(Runner);
                bridge.Shutdown += reason => Fail(reason.ToString());
                Session = gameObject.AddComponent<DuelMovementSession>();
                var settings = ChinaCloud.Settings();
                if (Ranked) settings.AppVersion = RankVersion;
                connecting = new CancellationTokenSource();
                var args = new StartGameArgs
                {
                    StartGameCancellationToken = connecting.Token,
                    GameMode = Ranked || plaza ? GameMode.AutoHostOrClient : create ? GameMode.Host : GameMode.Client,
                    SessionName = Ranked ? null : plaza ? "MirrorV2-SkyPlaza" : "MirrorV2-" + token,
                    CustomLobbyName = Ranked ? "CN-S1-Duel" : null,
                    SessionProperties = new System.Collections.Generic.Dictionary<string, SessionProperty> {
                        { "mirrorRoom", Ranked ? "rank1" : plaza ? "square1" : "private1" }
                    },
                    CustomPhotonAppSettings = settings,
                    PlayerCount = plaza ? 4 : 2,
                    IsVisible = plaza || Ranked,
                    EnableClientSessionCreation = plaza || create || Ranked,
                    SceneManager = gameObject.AddComponent<NetworkSceneManagerDefault>(),
                    ObjectProvider = gameObject.AddComponent<NetworkObjectProviderDefault>()
                };
                startup = Ranked ? StartRanked(args,bridge) : Runner.StartGame(args);
                var result = await startup;
                if (!this || closing) return;
                if (!result.Ok) { Fail(result.ShutdownReason.ToString()); return; }
                if (!ChinaCloud.InRegion(Runner)) { Fail("InvalidRegion"); Close(); return; }
                Code = Ranked ? "S1" : plaza ? "CN" : "CN-" + token.ToUpperInvariant();
                Session.Configure(bridge, Host);
                if (Host)
                {
                    var prefab = Resources.Load<NetworkObject>("DuelMovement");
                    if (!prefab || !Runner.Spawn(prefab)) Fail("无法创建对战台");
                }
                Debug.Log("[RoomUI] connected as " + (Host ? "P1" : "guest") + " region=" + Runner.SessionInfo.Region);
            }
            catch (Exception e) { if (this && !closing) { Debug.LogException(e); Fail("连接失败"); } }
            finally
            {
                connecting?.Dispose();
                connecting = null;
                startup = null;
            }
        }

        void Fail(string reason)
        {
            if (closing || reported) return;
            reported = true;
            RetrySearch = Ranked && Code == null && reason is "GameClosed" or "GameNotFound" or
                "GameIsFull" or "GameIdAlreadyExists" or "DisconnectedByPluginLogic" or "ServerInRoom";
            Failed?.Invoke(reason switch
            {
                "GameNotFound" or "GameClosed" => "房间不存在或已关闭，请核对版本与房间码。",
                "GameIsFull" => "房间已满，请联系房主。",
                "PhotonCloudTimeout" or "ConnectionTimeout" => "中国区连接超时，请检查网络后重试。",
                "InvalidRegion" or "InvalidAuthentication" => "中国区验证失败，请检查联机配置。",
                "Error" => "中国区连接失败，请检查网络后重试。",
                _ => "连接已断开 · " + reason
            });
        }

        public async void Close()
        {
            if (closing) return;
            closing = true;
            Failed = null;
            // Never destroy the runner while Fusion is still completing cloud setup.
            var pending = startup;
            if (pending != null && !pending.IsCompleted)
            {
                connecting?.Cancel();
                try { await pending; }
                catch (OperationCanceledException) { }
                catch (Exception e) { Debug.LogWarning(e.Message); }
            }
            try { if (Runner && !Runner.IsShutdown) await Runner.Shutdown(); }
            catch (Exception e) { Debug.LogWarning(e.Message); }
            if (this) Destroy(gameObject);
        }
    }
}
