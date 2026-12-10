using System;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using UnityEngine;
namespace FloodFill.ThreeD
{
    /// <summary>Normal player paths remain unchanged; isolated economy test routing is Editor-only.</summary>
    [UnityEngine.Scripting.APIUpdating.MovedFrom(true, sourceNamespace: "FloodFill.ThreeD", sourceAssembly: "Assembly-CSharp", sourceClassName: "FloodProfilePaths3D")]
    public static class ProfilePaths
    {
        public static string PersistentPath=>FloodFill.CloudSave.CloudProfileStorage.ResolvePath(DevicePath);
        public static string DevicePath
        {
            get
            {
#if UNITY_EDITOR
                if(!string.IsNullOrEmpty(EditorTestRoot))return EditorTestRoot;
#endif
                return Application.persistentDataPath;
            }
        }
        public static string Key(string key)=>FloodFill.CloudSave.CloudProfileStorage.PreferenceKey(UnroutedKey(key),key);
        public static string UnroutedKey(string key)
        {
#if UNITY_EDITOR
            var root=EditorTestRoot;
            if(!string.IsNullOrEmpty(root))
            {
                if(cachedRoot!=root){cachedRoot=root;using(var sha=SHA256.Create())cachedPrefix="FloodFill.EconomyTest."+BitConverter.ToString(sha.ComputeHash(Encoding.UTF8.GetBytes(root))).Replace("-","")+".";}
                return cachedPrefix+key;
            }
#endif
            return key;
        }
#if UNITY_EDITOR
        private static string cachedRoot,cachedPrefix;
        private const string SessionKey="FloodFill.SelectedEconomyTestRoot";
        public static string EditorTestRoot {get{var root=UnityEditor.SessionState.GetString(SessionKey,"");return IsIsolatedRoot(root)?root:"";}}
        public static string TestBase=>Path.GetFullPath(Path.Combine("UserSettings","FloodEconomyTests"));
        public static bool IsIsolatedRoot(string root)
        {
            if(string.IsNullOrWhiteSpace(root))return false;
            string full=Path.GetFullPath(root);if(Path.GetDirectoryName(full)!=TestBase)return false;
            var dir=new DirectoryInfo(full);
            while(dir!=null&&dir.FullName.StartsWith(Path.GetFullPath("UserSettings"),StringComparison.Ordinal))
            {if(dir.Exists&&(dir.Attributes&FileAttributes.ReparsePoint)!=0)return false;dir=dir.Parent;}
            return true;
        }
        public static void SetEditorTestRoot(string root)
        {
            if(Application.isPlaying)throw new InvalidOperationException("Select test profiles outside Play Mode.");
            if(!string.IsNullOrEmpty(root)&&!IsIsolatedRoot(root))throw new InvalidOperationException("Only the dedicated isolated test directory is allowed.");
            UnityEditor.SessionState.SetString(SessionKey,string.IsNullOrEmpty(root)?"":Path.GetFullPath(root));
        }
#endif
    }
}
