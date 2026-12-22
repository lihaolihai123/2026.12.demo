using System;
using Fusion;
using Fusion.Photon.Realtime;
using UnityEngine;
using Cd.Duel;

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
            // Rollback checkpoints change the network layout. Do not mix older players.
            settings.AppVersion = "Duel-Rollback-1";
            return settings;
        }

        public static bool InRegion(NetworkRunner runner) =>
            string.Equals(runner.SessionInfo.Region, Region, StringComparison.OrdinalIgnoreCase);
    }

    // One runner stays in the menu scene. Only the two seated players load an arena.
    public sealed class DuelRoom : MonoBehaviour
    {
        public bool Plaza { get; private set; }
        public NetworkRunner Runner { get; private set; }
        public DuelMovement Table { get; internal set; }
        public DuelMovementSession Session { get; private set; }
        public string Code { get; private set; }
        public bool Host => Runner && Runner.IsRunning && Runner.IsServer;
        public bool Live => Table && Table.Object && Table.Object.IsValid;
        public bool Seated => Live && (Host || Table.Room.Guest == Runner.LocalPlayer);
        public event Action<string> Failed;
        bool closing, reported;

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
                var args = new StartGameArgs
                {
                    GameMode = plaza ? GameMode.AutoHostOrClient : create ? GameMode.Host : GameMode.Client,
                    SessionName = plaza ? "MirrorV2-SkyPlaza" : "MirrorV2-" + token,
                    SessionProperties = new System.Collections.Generic.Dictionary<string, SessionProperty> {
                        { "mirrorRoom", plaza ? "square1" : "private1" }
                    },
                    CustomPhotonAppSettings = ChinaCloud.Settings(),
                    PlayerCount = plaza ? 4 : 2,
                    IsVisible = plaza,
                    EnableClientSessionCreation = plaza || create,
                    SceneManager = gameObject.AddComponent<NetworkSceneManagerDefault>(),
                    ObjectProvider = gameObject.AddComponent<NetworkObjectProviderDefault>()
                };
                var result = await Runner.StartGame(args);
                if (!this || closing) return;
                if (!result.Ok) { Fail(result.ShutdownReason.ToString()); return; }
                if (!ChinaCloud.InRegion(Runner)) { Fail("InvalidRegion"); Close(); return; }
                Code = plaza ? "CN" : "CN-" + token.ToUpperInvariant();
                Session.Configure(bridge, Host);
                if (Host)
                {
                    var prefab = Resources.Load<NetworkObject>("DuelMovement");
                    if (!prefab || !Runner.Spawn(prefab)) Fail("无法创建对战台");
                }
                Debug.Log("[RoomUI] connected as " + (Host ? "P1" : "guest") + " region=" + Runner.SessionInfo.Region);
            }
            catch (Exception e) { if (this && !closing) { Debug.LogException(e); Fail("连接失败"); } }
        }

        void Fail(string reason)
        {
            if (closing || reported) return;
            reported = true;
            Failed?.Invoke(reason switch
            {
                "GameNotFound" or "GameIsClosed" => "房间不存在或已关闭，请核对版本与房间码。",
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
            try { if (Runner && !Runner.IsShutdown) await Runner.Shutdown(); }
            catch (Exception e) { Debug.LogWarning(e.Message); }
            if (this) Destroy(gameObject);
        }
    }
}
