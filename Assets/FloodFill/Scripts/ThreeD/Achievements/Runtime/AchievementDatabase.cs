using System.Collections.Generic;
using UnityEngine;
namespace FloodFill.ThreeD.Achievements
{
    [CreateAssetMenu(menuName="Flood Fill/Achievements/Database")]
    [UnityEngine.Scripting.APIUpdating.MovedFrom(true, sourceNamespace: "FloodFill.ThreeD.Achievements", sourceAssembly: "Assembly-CSharp", sourceClassName: "FloodAchievementDatabase")]
    public sealed class AchievementDatabase:ScriptableObject,IAchievementCatalogProvider
    {
        [System.Serializable]public sealed class IconEntry { public string key;public Sprite sprite; }
        public List<IconEntry> extraIcons=new List<IconEntry>();
        public int catalogVersion=1;
        public List<AchievementDefinitionAsset> definitions=new List<AchievementDefinitionAsset>();
        public AchievementCatalogData Load()
        {
            var result=new AchievementCatalogData{version=catalogVersion,levelsPerCategory=LevelProgression.LevelCount};
            var rules=LevelProgression.Rules;
            result.supportedSizes=(int[])LevelRules.SupportedSizes.Clone();
            for(int i=0;i<4;i++)
            {
                var schedule=new int[100];for(int l=1;l<=100;l++)schedule[l-1]=rules.BoardSize(i,l);
                result.sizeSchedules[i]=new AchievementSizeSchedule(schedule){interval=1};
            }
            foreach(var asset in definitions)if(asset!=null)result.achievements.Add(asset.definition);
            result.achievements.Sort((a,b)=>a.order.CompareTo(b.order));return result;
        }
        public void SetIcon(string key,Sprite sprite){var entry=extraIcons.Find(e=>e.key==key);if(entry==null){entry=new IconEntry{key=key};extraIcons.Add(entry);}entry.sprite=sprite;}
        public Sprite Icon(string key){foreach(var a in definitions)if(a!=null&&a.definition.iconKey==key&&a.icon!=null)return a.icon;foreach(var entry in extraIcons)if(entry.key==key)return entry.sprite;return null;}
    }
}
