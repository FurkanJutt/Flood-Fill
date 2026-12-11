using System;
using System.Globalization;
using System.Text;
using FloodFill.CloudSave;
using FloodFill.PlatformServices;
using FloodFill.ThreeD;
using UnityEngine;
namespace FloodFill.Account
{
    // A game-profile name, separate from the Google Play Games identity.
    // The existing profile routing, snapshot and conflict resolution own its storage.
    public static class AccountProfile
    {
        public const string UsernameKey="FloodFill.Account.Username.v1";
        public static string Username=>PlayerPrefs.GetString(ProfilePaths.Key(UsernameKey),"");
        public static string EditContext=>ProfilePaths.PersistentPath+"|"+CloudSaveService.Instance?.Metadata?.ownerId+"|"+GooglePlayGamesManager.Instance?.PlayerId;
        public static bool CanEdit
        {
            get
            {
                _=ProfilePaths.PersistentPath;
                var cloud=CloudSaveService.Instance;var auth=GooglePlayGamesManager.Instance;
                return CloudProfileStorage.RoutingError==null&&cloud?.Busy!=true&&cloud?.PendingDecision!=true&&auth?.IsAuthenticationInProgress!=true&&
                    !(auth?.IsAuthenticated==true&&!string.IsNullOrEmpty(cloud?.Metadata?.ownerId)&&cloud.Metadata.ownerId!=auth.PlayerId);
            }
        }
        public static bool Normalize(string value,out string name,out string error)
        {
            name="";error=null;
            try{name=(value??"").Trim().Normalize(NormalizationForm.FormC);}catch(ArgumentException){error="Please enter a valid username.";return false;}
            if(name.Length<3||name.Length>24){error="Use 3–24 characters for your username.";return false;}
            foreach(char c in name)
                if(!char.IsLetterOrDigit(c)&&CharUnicodeInfo.GetUnicodeCategory(c)!=UnicodeCategory.NonSpacingMark&&c!=' '&&c!='.'&&c!='_'&&c!='-')
                {error="Use letters, numbers, spaces, . _ or -";return false;}
            if(!Array.Exists(name.ToCharArray(),char.IsLetterOrDigit)){error="Include at least one letter or number.";return false;}
            return true;
        }
        public static bool ValidStoredName(string name)=>Normalize(name,out var normalized,out _)&&normalized==name;
        public static bool TrySave(string value,string expectedContext,out string error)
        {
            if(expectedContext!=EditContext){error="The active account changed. Please review the username again.";return false;}
            if(!CanEdit){error="Please finish the current cloud operation or review saved progress before editing.";return false;}
            if(!Normalize(value,out var name,out error))return false;
            string key=ProfilePaths.Key(UsernameKey),old=Username;bool existed=PlayerPrefs.HasKey(key);
            if(name==old)return true;
            try
            {
                PlayerPrefs.SetString(key,name);PlayerPrefs.Save();CloudPersistenceEvents.Notify();return true;
            }
            catch(Exception)
            {
                if(existed)PlayerPrefs.SetString(key,old);else PlayerPrefs.DeleteKey(key);
                error="Your username could not be saved. Please try again.";return false;
            }
        }
    }
}
