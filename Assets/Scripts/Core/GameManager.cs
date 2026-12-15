using UnityEngine;
using UnityEngine.Events;
using UnityEngine.InputSystem;

namespace ArenaDemo
{
    public sealed class GameManager : MonoBehaviour
    {
        public FighterController player, dummy;
        public ArenaBounds arena;
        public Vector3 playerSpawn = new(-2, 0, 0);
        public Vector3 dummySpawn = new(2, 0, 0);
        public InputActionAsset controls;
        [Tooltip("将程序 B 的 ResetHealth() 绑定到这里。")]
        public UnityEvent onRoundReset = new();
        InputAction move;
        bool enabledHere;

        void OnEnable()
        {
            move = controls.FindAction("Player/Move", true);
            enabledHere = !move.enabled;
            move.Enable();
        }

        void OnDisable()
        {
            if (enabledHere) move?.Disable();
            move = null;
        }

        void Start() => ResetRound();

        void Update()
        {
            if (Keyboard.current != null && Keyboard.current.rKey.wasPressedThisFrame)
            {
                ResetRound();
                return;
            }
            Simulate(move.ReadValue<Vector2>(), Time.deltaTime);
        }

        public void Simulate(Vector2 input, float seconds)
        {
            player.Step(input, seconds, arena, dummy);
            dummy.Step(Vector2.zero, seconds, arena, player);
        }

        [ContextMenu("Reset Round")]
        public void ResetRound()
        {
            dummy.transform.position = arena.Constrain(arena.transform.position + dummySpawn, dummy.radius);
            player.transform.position = arena.Constrain(arena.transform.position + playerSpawn, player.radius);
            Simulate(Vector2.zero, 0);
            player.ResetPose(dummy);
            dummy.ResetPose(player);
            onRoundReset.Invoke();
        }
    }
}
