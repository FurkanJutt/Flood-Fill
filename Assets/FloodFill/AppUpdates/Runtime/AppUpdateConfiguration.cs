using UnityEngine;
namespace FloodFill.AppUpdates
{
    [CreateAssetMenu(menuName="Flood Fill/Application Updates",fileName="AppUpdateConfiguration")]
    public sealed class AppUpdateConfiguration:ScriptableObject
    {
        public bool enabledUpdates=true,automaticStartupCheck=true,flexibleUpdates=true,immediateUpdates=true;
        [Range(0,5)] public int immediatePriorityThreshold=4;
        [Min(0)] public float startupWaitingLimit=5;
        [Min(1)] public float checkTimeout=15;
        [Min(0)] public float cloudWaitingLimit=5;
        [Min(30)] public float nativeConfirmationTimeout=120,downloadStallTimeout=300;
        [Tooltip("Detailed logs only in the Editor or a Development Build.")] public bool diagnosticLogging=true;
        public static AppUpdateConfiguration Asset=>Resources.Load<AppUpdateConfiguration>("AppUpdateConfiguration");
    }
}
