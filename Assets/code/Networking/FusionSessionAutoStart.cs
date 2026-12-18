using System;
using System.Linq;
using Fusion;
using Fusion.Photon.Realtime;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace ArenaDemo.Networking
{
    /// <summary>
    /// 本地联机测试入口：Unity Editor 自动创建 Host，独立客户端自动加入同名房间。
    /// 将此组件与 NetworkRunner、FusionFightingInputBridge 放在同一个物体上。
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(NetworkRunner))]
    public sealed class FusionSessionAutoStart : MonoBehaviour
    {
        [SerializeField] private string sessionName = "ArenaDemoRoom";
        [SerializeField, Min(2)] private int playerCount = 2;

        private NetworkRunner runner;
        private bool startRequested;
        public event Action<NetworkRunner> Started;
        public event Action<string> Failed;

        private async void Start()
        {
            if (startRequested)
                return;

            startRequested = true;
            runner = GetComponent<NetworkRunner>();

            if (runner == null)
            {
                Debug.LogError("NetworkManager 上没有 NetworkRunner，无法启动联机。", this);
                return;
            }

            // OnInput 只会在启用输入的 Runner 上被调用。
            runner.ProvideInput = true;

            var inputBridge = GetComponent<FusionFightingInputBridge>();
            if (inputBridge != null)
                inputBridge.BindRunner(runner);

            var sceneManager = runner.GetComponent<NetworkSceneManagerDefault>();
            if (sceneManager == null)
                sceneManager = runner.gameObject.AddComponent<NetworkSceneManagerDefault>();

            var objectProvider = runner.GetComponent<NetworkObjectProviderDefault>();
            if (objectProvider == null)
                objectProvider = runner.gameObject.AddComponent<NetworkObjectProviderDefault>();

#if UNITY_EDITOR
            var gameMode = GameMode.Host;
#else
            var gameMode = GameMode.Client;
#endif
            var args = Environment.GetCommandLineArgs();
            if (args.Contains("-networkHost"))
                gameMode = GameMode.Host;
            int roomIndex = Array.IndexOf(args, "-networkRoom");
            if (roomIndex >= 0 && roomIndex + 1 < args.Length)
                sessionName = args[roomIndex + 1];
            var settings = PhotonAppSettings.Global.AppSettings.GetCopy();
            int regionIndex = Array.IndexOf(args, "-networkRegion");
            if (regionIndex >= 0 && regionIndex + 1 < args.Length)
                settings.FixedRegion = args[regionIndex + 1];
            Application.runInBackground = true;
            if (Application.isBatchMode)
                Application.targetFrameRate = 60;

            var sceneInfo = new NetworkSceneInfo();
            var activeScene = SceneManager.GetActiveScene();
            if (activeScene.buildIndex >= 0)
                sceneInfo.AddSceneRef(SceneRef.FromIndex(activeScene.buildIndex), LoadSceneMode.Additive);

            Debug.Log($"正在以 {gameMode} 模式连接 Session：{sessionName}", this);

            try
            {
                var result = await runner.StartGame(new StartGameArgs
                {
                    GameMode = gameMode,
                    CustomPhotonAppSettings = settings,
                    SessionName = sessionName,
                    IsVisible = false,
                    PlayerCount = playerCount,
                    Scene = sceneInfo,
                    SceneManager = sceneManager,
                    ObjectProvider = objectProvider
                });

                if (result.Ok)
                {
                    Debug.Log($"Fusion 已启动：{gameMode}，Session={sessionName}，本地玩家={runner.LocalPlayer}", this);
                    Debug.Log($"[Room] {gameMode} ready room={sessionName} region={runner.SessionInfo.Region}");
                    if (Started != null) Started(runner);
                    else InvokeRepeating(nameof(ReportState), 0.5f, 0.5f);
                }
                else
                {
                    Debug.LogError($"Fusion 启动失败：{result.ShutdownReason}；{result.ErrorMessage}", this);
                    Failed?.Invoke(result.ShutdownReason.ToString());
                }
            }
            catch (System.Exception exception)
            {
                Debug.LogException(exception, this);
                Failed?.Invoke(exception.GetType().Name);
            }
        }

        private string lastState;

        private void ReportState()
        {
            if (runner == null || !runner.IsRunning)
            {
                CancelInvoke(nameof(ReportState));
                return;
            }
            var objects = runner.GetAllNetworkObjects();
            var cubes = objects.Where(obj => obj.IsValid && obj.GetComponent<NetworkTransform>()).ToArray();
            var state = $"players={runner.ActivePlayers.Count()} cubes={cubes.Length}";
            if (cubes.Length == 1)
                state += $" id={cubes[0].Id} position={cubes[0].transform.position}";
            if (state == lastState) return;
            lastState = state;
            Debug.Log($"[Room] {state}", this);
        }
    }
}
