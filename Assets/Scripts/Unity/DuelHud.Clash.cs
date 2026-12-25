using Cd.Combat;
using UnityEngine;

namespace Cd.Duel
{
    public sealed partial class DuelHud
    {
        CloudeDuel clashDuel;
        Camera clashCamera;
        bool showingClash;

        void Start()
        {
            // 菜单以 Additive 加载场地，只找与这个 HUD 同场景的对战相机。
            foreach (var duel in FindObjectsByType<CloudeDuel>(FindObjectsSortMode.None))
            {
                if (duel.gameObject.scene != gameObject.scene) continue;
                clashDuel = duel;
                clashCamera = duel.GetComponent<Camera>();
                break;
            }
        }

        void LateUpdate()
        {
            if (!clashDuel || !clashCamera) return;
            var state = clashDuel.State;
            if (!DuelClash.IsActive(state))
            {
                showingClash = false;
                return;
            }
            if (showingClash) return;
            showingClash = true;
            var a = state.Player;
            var b = state.Rival;

            // 只借用一套现有火花，固定在相交瞬间的世界坐标，不生成虚假的命中或连击。
            left.contact = new Vector3((float)((a.X + b.X) * .5),
                (float)((a.Y + b.Y) * .5 + Strike.Get(a.Move).Height), 0);
            left.contactTime = 1.1f;
            left.kind = CombatEventKind.Hit;
            left.parry.text = "角力";
            Effects(clashCamera, left, a);
        }
    }
}
