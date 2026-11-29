using System;
using UnityEngine;
namespace FloodFill.ThreeD
{
    /// <summary>Independent consumable stock. Does not use power-up settings, slots or save files.</summary>
    public static class FloodAutoSolverInventory3D
    {
        private const string Key="FloodFill3D.AutoSolverCount.v1";
        public static int Count=>Mathf.Max(0,PlayerPrefs.GetInt(Key,0));
        public static event Action Changed;
        public static string LastError {get;private set;}
        public static bool Add(int amount)=>Save((int)Math.Max(0,Math.Min(int.MaxValue,(long)Count+amount)));
        public static bool TryUse()=>Count>0&&Save(Count-1);
        private static bool Save(int count)
        {
            int previous=Count;
            try{PlayerPrefs.SetInt(Key,count);PlayerPrefs.Save();LastError=null;}
            catch(Exception error)
            {PlayerPrefs.SetInt(Key,previous);LastError="Auto Solver stock could not be saved: "+error.Message;Debug.LogWarning(LastError);return false;}
            Changed?.Invoke();return true;
        }
    }
}
