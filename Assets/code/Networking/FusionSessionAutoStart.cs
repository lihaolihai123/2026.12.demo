using System.Threading.Tasks;
using Fusion;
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
                    SessionName = sessionName,
                    PlayerCount = playerCount,
                    Scene = sceneInfo,
                    SceneManager = sceneManager,
                    ObjectProvider = objectProvider
                });

                if (result.Ok)
                {
                    Debug.Log($"Fusion 已启动：{gameMode}，Session={sessionName}，本地玩家={runner.LocalPlayer}", this);
                }
                else
                {
                    Debug.LogError($"Fusion 启动失败：{result.ShutdownReason}；{result.ErrorMessage}", this);
                }
            }
            catch (System.Exception exception)
            {
                Debug.LogException(exception, this);
            }
        }
    }
}
