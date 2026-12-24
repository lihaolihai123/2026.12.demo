using System;
using System.Collections.Generic;
using Cd.Combat;
using Photon.Client;
using Photon.Realtime;
using UnityEngine;

namespace ArenaDemo.Networking
{
    // An isolated CN room exchanges the top 100. Devices keep the last board when
    // the room empties. Only public profile IDs, scores and W/L counts go on the wire.
    internal sealed class RankDirectory
    {
        const string SaveKey = "Duel.Ranked.CN.S1";
        const string BoardVersion = "Duel-CN-Board-S1";
        const string Key = "top";
        [Serializable] sealed class Board { public List<RankCard> rows; }
        public readonly SeasonRecord Record;
        public string Status { get; private set; } = "本机缓存";
        public bool Changed { get; set; }
        public bool Synced => client != null && client.InRoom && Status == "中国区已同步";
        RealtimeClient client;
        bool joining;
        float deadline, nextCheck;
        string cached, seen;

        public RankDirectory()
        {
            try
            {
                var json = PlayerPrefs.GetString(SaveKey, "");
                if (json.Length > 0) Record = JsonUtility.FromJson<SeasonRecord>(json);
            }
            catch (ArgumentException) { Debug.LogWarning("排位记录无法读取"); }
            if (Record == null || !Record.self.Valid)
                Record = new SeasonRecord { self = new RankCard { id = Guid.NewGuid().ToString("N") } };
            Record.board = RankLadder.Merge(Record.board ?? new List<RankCard>(),Array.Empty<RankCard>(),Record.self);
            // Closing the program in a live ranked match cannot cancel its loss.
            if (Record.pending) Record.Resolve(false, default);
            Save();
        }

        public void Save()
        {
            PlayerPrefs.SetString(SaveKey,JsonUtility.ToJson(Record));
            PlayerPrefs.Save();
            cached = JsonUtility.ToJson(new Board { rows = Record.board });
            seen = null;
            Changed = true;
        }

        void SetStatus(string value)
        {
            if (Status != value) Changed = true;
            Status = value;
        }

        public void Connect()
        {
            if (client != null) { nextCheck = 0; seen = null; return; }
            var settings = ChinaCloud.Settings();
            settings.AppVersion = BoardVersion;
            settings.Protocol = ConnectionProtocol.Tcp;
            settings.AuthMode = AuthModeOption.Auth;
            client = new RealtimeClient { ClientType = ClientAppType.Fusion };
            joining = false;
            seen = null;
            nextCheck = 0;
            deadline = Time.unscaledTime + 25;
            SetStatus("正在同步中国区…");
            try { if (!client.ConnectUsingSettings(settings)) Close(); }
            catch (Exception) { Close(); }
        }

        public void Close()
        {
            if (client != null) client.Disconnect();
            client = null;
            SetStatus("本机缓存");
        }

        public void Tick()
        {
            if (client == null) return;
            try
            {
                client.Service();
                if (client.State == ClientState.Disconnected || (!client.InRoom && Time.unscaledTime > deadline))
                { Close(); return; }
                if (client.State == ClientState.ConnectedToMasterServer)
                {
                    if (joining || client.CurrentRegion != ChinaCloud.Region) { Close(); return; }
                    joining = client.OpJoinOrCreateRoom(new EnterRoomArgs {
                        RoomName = "Season-One", RoomOptions = new RoomOptions {
                            IsVisible = false, MaxPlayers = 32, EmptyRoomTtl = 60000,
                            Plugins = new[] { "FusionPlugin" },
                            CustomRoomProperties = new PhotonHashtable { {Key,cached} }
                        }
                    });
                    if (!joining) Close();
                    return;
                }
                if (!client.InRoom || Time.unscaledTime < nextCheck) return;
                nextCheck = Time.unscaledTime + .65f;
                var room = client.CurrentRoom;
                if (!(room.CustomProperties[Key] is string json) || json.Length > 16384)
                { Close(); return; }
                if (json == seen) return;
                var remote = JsonUtility.FromJson<Board>(json);
                if (remote?.rows == null || remote.rows.Count > RankLadder.Capacity) { Close(); return; }
                var merged = RankLadder.Merge(Record.board,remote.rows,Record.self);
                string canonical = JsonUtility.ToJson(new Board { rows = merged });
                if (canonical != cached) { Record.board = merged; Save(); }
                if (canonical == json)
                {
                    seen = json;
                    SetStatus("中国区已同步");
                    return;
                }
                // Compare-and-swap: if another result arrived concurrently, merge again.
                seen = null;
                SetStatus("正在更新榜单…");
                if (!room.SetCustomProperties(new PhotonHashtable { {Key,canonical} },
                    new PhotonHashtable { {Key,json} })) Close();
            }
            catch (Exception e) { Debug.LogWarning("[Rank] "+e.GetType().Name); Close(); }
        }
    }
}
