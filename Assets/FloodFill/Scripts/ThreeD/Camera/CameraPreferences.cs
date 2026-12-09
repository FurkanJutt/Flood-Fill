using System;
using System.IO;
using UnityEngine;
namespace FloodFill.ThreeD
{
    [Serializable]
    public sealed class CameraPreferences
    {
        public int version=1;
        public float rotation=1,zoom=1,pan=1;
        public bool panEnabled=true;
        static string PathName=>Path.Combine(ProfilePaths.PersistentPath,"camera-settings.json");
        static float Valid(float value)=>float.IsNaN(value)||float.IsInfinity(value)?1:Mathf.Clamp(value,.25f,3f);
        public void Validate(){rotation=Valid(rotation);zoom=Valid(zoom);pan=Valid(pan);}
        public static CameraPreferences Load()
        {
            try{if(File.Exists(PathName)){var data=JsonUtility.FromJson<CameraPreferences>(File.ReadAllText(PathName));if(data!=null&&data.version==1){data.Validate();return data;}}}
            catch(Exception e){Debug.LogWarning("Camera settings could not be read: "+e.Message);}
            return new CameraPreferences();
        }
        public void Save()
        {
            try{Validate();Directory.CreateDirectory(ProfilePaths.PersistentPath);var temp=PathName+".tmp";File.WriteAllText(temp,JsonUtility.ToJson(this));if(File.Exists(PathName))File.Replace(temp,PathName,null);else File.Move(temp,PathName);}
            catch(Exception e){Debug.LogWarning("Camera settings could not be saved: "+e.Message);}
        }
    }
}
