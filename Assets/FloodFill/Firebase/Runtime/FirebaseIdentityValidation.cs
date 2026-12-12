using System.Collections;
using System.Collections.Generic;
using System.Linq;

namespace FloodFill.RemoteServices
{
    internal static class FirebaseIdentityValidation
    {
        internal const string Provider = "playgames.google.com";
        internal static string Basic(bool exists,bool anonymous,string uid,string provider)
        {
            if(!exists)return "Missing Firebase user";
            if(anonymous)return "Anonymous Firebase user";
            if(string.IsNullOrEmpty(uid))return "Missing Firebase UID";
            return string.IsNullOrEmpty(provider)?"Missing Play Games provider identity":null;
        }
        internal static string[] PlayGamesIdentities(IDictionary<string,object> claims)
        {
            object firebase=null,identities=null,ids=null;
            claims?.TryGetValue("firebase",out firebase);
            Get(firebase,"identities",out identities);Get(identities,Provider,out ids);
            if(!(ids is IEnumerable values)||ids is string)return null;
            var array=values.Cast<object>().ToArray();
            return array.All(v=>v is string)?array.Cast<string>().ToArray():null;
        }
        static void Get(object map,string key,out object value)
        {value=null;if(map is IDictionary<string,object> typed)typed.TryGetValue(key,out value);else if(map is IDictionary plain&&plain.Contains(key))value=plain[key];}
        internal static string Validate(string tokenProvider,string[] tokenIds,string providerId,string requested,string before,string after,bool generationUnchanged,bool currentUserUnchanged)
        {
            if(tokenProvider!=Provider)return "Token sign-in provider is not Play Games";
            if(string.IsNullOrEmpty(providerId)||tokenIds==null||!tokenIds.Contains(providerId))return "Firebase provider identity is absent from token identities";
            if(string.IsNullOrEmpty(requested)||before!=requested||after!=requested)return "Native Play Games account changed";
            if(!generationUnchanged)return "Authentication generation changed";
            return currentUserUnchanged?null:"Firebase current user or native session changed";
        }
    }
}
