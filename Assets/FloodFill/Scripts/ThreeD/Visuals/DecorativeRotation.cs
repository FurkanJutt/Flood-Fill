using UnityEngine;

namespace FloodFill.ThreeD
{
    [UnityEngine.Scripting.APIUpdating.MovedFrom(true, sourceNamespace: "FloodFill.ThreeD", sourceAssembly: "Assembly-CSharp", sourceClassName: "DecorativeRotation3D")]
    public sealed class DecorativeRotation : MonoBehaviour
    {
        private void Update()
        {
            transform.Rotate(0f, 12f * Time.unscaledDeltaTime, 0f, Space.World);
        }
    }
}
