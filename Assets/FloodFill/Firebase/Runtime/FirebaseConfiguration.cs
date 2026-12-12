using UnityEngine;
namespace FloodFill.RemoteServices
{
    [CreateAssetMenu(menuName="Flood Fill/Firebase Configuration")]
    public sealed class FirebaseConfiguration:ScriptableObject
    {
        public bool integrationEnabled=true,authenticationEnabled=true,profileSynchronizationEnabled=true,remoteRewardsEnabled=true,developmentLogging=true;
        [Header("Messaging")] public bool messagingEnabled=true,notificationPermissionRequestEnabled=true,foregroundNotificationDisplayEnabled=true;
        [Header("Synchronization and retries")]
        [Min(30)] public float profileSyncInterval=120;
        [Min(30)] public float rewardRefreshInterval=900;
        [Min(5)] public float networkTimeout=30;
        [Min(5)] public float retryDelay=15;
        [Min(30)] public float maximumRetryDelay=600;
        [Range(0,10)] public int automaticRetries=3;
        public static FirebaseConfiguration Asset=>Resources.Load<FirebaseConfiguration>("FirebaseConfiguration");
    }
}
