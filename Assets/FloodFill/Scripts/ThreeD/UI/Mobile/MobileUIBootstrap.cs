using UnityEngine;
using UnityEngine.UI;

namespace FloodFill.ThreeD
{
    [UnityEngine.Scripting.APIUpdating.MovedFrom(true, sourceNamespace: "FloodFill.ThreeD", sourceAssembly: "Assembly-CSharp", sourceClassName: "FloodFillMobileUIBootstrap3D")]
    internal static class MobileUIBootstrap
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void AttachToExistingDemoScene()
        {
            GameManager manager = Object.FindAnyObjectByType<GameManager>();
            if (manager == null || manager.BoardManager == null || manager.BoardManager.VoxelPrefab == null)
                return;

            MobileUI ui = Object.FindAnyObjectByType<MobileUI>();
            if (ui == null)
            {
                Debug.LogError("The scene needs its authored FloodFillCanvas prefab. Use Tools > Flood Fill > UI > Install Editable UI in Demo Scene.");
                return;
            }
            if (ui.IsBuilt) return;

            Canvas canvas = Object.FindAnyObjectByType<Canvas>();
            if (canvas == null) return;
            ui.Initialize(manager, canvas.transform, manager.BoardManager.VoxelPrefab);
        }
    }
}
