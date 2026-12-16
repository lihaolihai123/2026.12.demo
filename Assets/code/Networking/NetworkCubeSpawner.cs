using Fusion;
using UnityEngine;

namespace ArenaDemo.Networking
{
    /// <summary>
    /// 房间有玩家加入时，由 Host 生成一个共享网络方块。
    /// 将此组件挂在 NetworkRunner 所在的 NetworkManager 上。
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class NetworkCubeSpawner : SimulationBehaviour, IPlayerJoined
    {
        [SerializeField] private NetworkObject cubePrefab;
        [SerializeField] private Vector3 spawnPosition = new Vector3(0f, 1f, 0f);

        private bool cubeSpawned;

        public void PlayerJoined(PlayerRef player)
        {
            // Host/Server 是此对象的 State Authority，客户端不自行重复生成。
            if (!Runner.IsServer || cubeSpawned)
                return;

            if (cubePrefab == null)
            {
                Debug.LogError("NetworkCubeSpawner 没有指定 Cube Prefab。", this);
                return;
            }

            cubeSpawned = true;
            Runner.Spawn(cubePrefab, spawnPosition, Quaternion.identity);
            Debug.Log($"Host 已生成共享网络方块，触发加入的玩家：{player}", this);
        }
    }
}
