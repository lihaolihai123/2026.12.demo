using UnityEngine;

namespace Cd.Duel
{
    // For a standalone Animator/Timeline playing exported .anim clips.
    // The duel and the review tool already perform this step inside SheetRig.
    [DefaultExecutionOrder(100), DisallowMultipleComponent]
    public sealed class FighterSurfaceContacts : MonoBehaviour
    {
        [Tooltip("Optional second performer in a paired Timeline.")]
        public FighterSurfaceContacts opponent;
        SheetRig rig;

        void Awake()
        {
            bool fish = false;
            foreach (var skin in GetComponentsInChildren<SkinnedMeshRenderer>(true))
                if (skin.name == "大肥鱼_mesh") { fish = true; break; }
            rig = new SheetRig(transform,fish);
        }

        void LateUpdate() => rig.SyncSurfaceContacts(
            opponent && opponent != this && opponent.isActiveAndEnabled ? opponent.rig : null);
        void OnDisable() => rig?.ClearSurfaceContacts();
    }
}
