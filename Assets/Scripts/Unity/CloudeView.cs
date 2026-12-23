using Cd.Combat;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Cd.Duel
{
    internal sealed class CloudeView
    {
        readonly Transform root;

        public CloudeView(GameObject prefab, string playerName, Scene scene)
        {
            root = new GameObject(playerName).transform;
            if (root.gameObject.scene != scene)
                SceneManager.MoveGameObjectToScene(root.gameObject, scene);

            var model = Object.Instantiate(prefab, root);
            // Both EFStudio rigs place their skin root at sole height. BigFish07's
            // soles sit 3.34 cm below its prefab origin. Align the model only once.
            var ground = model.GetComponentInChildren<SkinnedMeshRenderer>().rootBone;
            model.transform.localPosition -= Vector3.up * root.InverseTransformPoint(ground.position).y;
        }

        public void Dispose()
        {
            root.gameObject.SetActive(false);
            Object.Destroy(root.gameObject);
        }

        public void Apply(FighterSnapshot fighter)
        {
            // Both models face -Z at rest. Keep the same five-degree turn toward
            // the camera and leave every bone and blend shape in its authored A-pose.
            root.SetPositionAndRotation(
                new Vector3((float)fighter.X, (float)fighter.Y, 0),
                Quaternion.Euler(0, -85f * fighter.Facing, 0));
        }
    }
}
