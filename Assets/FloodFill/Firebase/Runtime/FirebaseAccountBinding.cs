using System;
using System.IO;
using FloodFill.CloudSave;
using FloodFill.ThreeD;
using UnityEngine;

namespace FloodFill.RemoteServices
{
    // Local continuity guard, separate from gameplay saves, wallet and inventory.
    // This is not independent server proof of the native Play Games account.
    internal static class FirebaseAccountBinding
    {
        [Serializable] sealed class Binding {public int version=1;public string nativeId,profileId,uid,providerId;}
        internal static void VerifyOrCreate(FirebaseIdentity identity,string profileId)
        {
            if(identity==null||string.IsNullOrEmpty(identity.playId)||string.IsNullOrEmpty(identity.uid)||string.IsNullOrEmpty(identity.firebasePlayGamesProviderId)||string.IsNullOrEmpty(profileId))
                throw new InvalidOperationException("Firebase account binding evidence is incomplete.");
            foreach(var claim in RemoteRewardLedger.Claims)
                if(claim.profileId==profileId&&(claim.playId!=identity.playId||claim.uid!=identity.uid))
                    throw new InvalidOperationException("Existing Firebase claim history belongs to a different account. Remote operations are blocked for review.");
            string path=Path.Combine(ProfilePaths.DevicePath,"firebase-bindings-v1",CloudProfileStorage.Hash(identity.playId+"|"+profileId)+".json");
            if(File.Exists(path))
            {
                var saved=JsonUtility.FromJson<Binding>(File.ReadAllText(path));
                if(saved==null||saved.version!=1||saved.nativeId!=identity.playId||saved.profileId!=profileId||saved.uid!=identity.uid||saved.providerId!=identity.firebasePlayGamesProviderId)
                    throw new InvalidOperationException("Firebase account binding changed unexpectedly. Remote operations are blocked; the existing binding is preserved for review.");
                return;
            }
            CloudProfileStorage.AtomicText(path,JsonUtility.ToJson(new Binding{nativeId=identity.playId,profileId=profileId,uid=identity.uid,providerId=identity.firebasePlayGamesProviderId}));
        }
    }
}
