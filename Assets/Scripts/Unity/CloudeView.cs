using Cd.Combat;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Cd.Duel
{
    internal sealed class CloudeView
    {
        readonly Transform root;
        readonly FighterMotion motion;

        public CloudeView(GameObject prefab, string playerName, Scene scene, bool fish)
        {
            root = new GameObject(playerName).transform;
            if (root.gameObject.scene != scene)
                SceneManager.MoveGameObjectToScene(root.gameObject, scene);

            var model = Object.Instantiate(prefab, root);
            motion = new FighterMotion(model.transform, fish, pairedUpdate: true);
        }

        public void Dispose()
        {
            root.gameObject.SetActive(false);
            Object.Destroy(root.gameObject);
        }

        public void ResolvePair(CloudeView rival) => motion.ResolvePair(rival.motion);

        public void ResetMotion() => motion.Reset();

        public void Apply(FighterSnapshot fighter, float tick, bool ended, float finish, bool won, float? actionFrame = null)
        {
            root.position = new Vector3((float)fighter.X, (float)fighter.Y, 0);
            motion.Apply(fighter, tick, ended, finish, won, actionFrame ?? fighter.ActionFrame);
        }
    }
}
