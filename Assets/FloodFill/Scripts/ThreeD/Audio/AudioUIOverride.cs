using UnityEngine;

namespace FloodFill.ThreeD.Audio
{
    /// <summary>Optional exception for unusual controls. Ordinary controls need no component.</summary>
    [DisallowMultipleComponent]
    [UnityEngine.Scripting.APIUpdating.MovedFrom(true, sourceNamespace: "FloodFill.ThreeD.Audio", sourceAssembly: "Assembly-CSharp", sourceClassName: "FloodAudioUIOverride")]
    public sealed class AudioUIOverride : MonoBehaviour
    {
        public bool silent;
        public Sound sound = Sound.ButtonClick;
    }
}
