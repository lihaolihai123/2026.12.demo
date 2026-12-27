using Cd.Combat;
using UnityEngine;

namespace Cd.Duel
{
    public sealed partial class DuelHud
    {
        CloudeDuel clashDuel;
        Camera clashCamera;
        bool showingClash;

        // Reuse the side's spark strip after knockdown. The combat frame drives
        // the entire effect, so pausing or redrawing a frame cannot restart it.
        internal void DrawLanding(Camera camera, in MatchSnapshot state)
        {
            if (state.Player.State == FighterStateType.KnockedDown)
                FloorSparks(camera, left, state.Player);
            if (state.Rival.State == FighterStateType.KnockedDown)
                FloorSparks(camera, right, state.Rival);
        }

        void FloorSparks(Camera camera, Side side, in FighterSnapshot fighter)
        {
            float t = Mathf.Clamp01((fighter.ActionFrame - 1) / 10f);
            side.burst.alpha = .72f * (1 - t);
            if (t >= 1) return;
            side.parry.text = "";
            ((RectTransform)side.burst.transform).anchoredPosition =
                Project(camera, new Vector3((float)fighter.X, .035f, 0));
            // Flatten the spray along the ground, with the shorter streaks rising
            // and falling in an arc. Do not reset the health trail or combo timer.
            float width = 22f + 128f * t * (2 - t);
            float rise = 100f * t * (1 - t);
            for (int i = 0; i < side.sparks.Length; i++)
            {
                var ray = side.sparks[i];
                var axis = ray.localRotation * Vector3.right;
                float flat = Mathf.Abs(axis.x);
                ray.anchoredPosition = new Vector2(axis.x * width, Mathf.Abs(axis.y) * rise);
                ray.localScale = new Vector3((.14f + .56f * flat) * (1 - t), .48f, 1);
            }
        }

        internal void ShowClash(Vector3 contact)
        {
            left.contact = contact;
            left.contactTime = 1.1f;
            left.impactScale = 1.16f;
            left.kind = CombatEventKind.Hit;
            left.parry.text = "角力";
        }

        void Start()
        {
            if (strokes) return;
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
            if (strokes || !clashDuel || !clashCamera) return;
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
            ShowClash(new Vector3((float)((a.X + b.X) * .5),
                (float)((a.Y + b.Y) * .5 + Strike.Get(a.Move).Height), 0));
            Effects(clashCamera, left, a);
        }
    }
}
