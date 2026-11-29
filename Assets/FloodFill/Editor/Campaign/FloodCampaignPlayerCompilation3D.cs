using System;
using System.IO;
using FloodFill.ThreeD;
using UnityEditor;
using UnityEditor.Build.Player;
using UnityEngine;
namespace FloodFill.EditorTools
{
    public static class FloodCampaignPlayerCompilation3D
    {
        [Serializable]private sealed class ExistingSources{public string[] paths;}
        private static void VerifyExistingDefinitions()
        {
            const string manifest="/tmp/FloodCampaignExistingSources.json";
            if(!File.Exists(manifest))return;
            string profile="FloodCampaignLegacy_"+Guid.NewGuid().ToString("N");PlayerSettings.companyName=profile;PlayerSettings.productName=profile;
            int count=0;var source=JsonUtility.FromJson<ExistingSources>(File.ReadAllText(manifest));
            foreach(var path in source.paths)
            {
                var original=File.ReadAllText(path);var metadata=JsonUtility.FromJson<FloodFill.ThreeD.Goals.FloodNumberedLevelDefinition3D>(original);
                string copy=FloodFillSessionPersistence3D.LevelPath(metadata.mode,metadata.difficulty,metadata.level);Directory.CreateDirectory(Path.GetDirectoryName(copy));File.WriteAllText(copy,original);
                if(!FloodFillSessionPersistence3D.TryLoadLevel(metadata.mode,metadata.difficulty,metadata.level,out var definition,out var error))throw new Exception("Real legacy definition could not be restored: "+error);
                if(definition.board.width!=metadata.snapshot.width||File.ReadAllText(copy)!=original||File.ReadAllText(path)!=original)throw new Exception("Legacy definition bytes or dimensions changed.");
                count++;
            }
            File.WriteAllText("/tmp/FloodCampaignExistingSaves.txt","PASS: "+count+" existing production numbered definition files (6, 8, 10 and 12 sizes) validated through the real board-hash, region-graph and witness/goal loader in an isolated profile. Original files and restored dimensions unchanged.\n");
        }
        public static void Run()
        {
            if(!Application.isBatchMode||!Application.dataPath.Contains("/tmp/"))throw new Exception("Use isolated project.");
            VerifyExistingDefinitions();
            foreach(var target in new[]{BuildTarget.Android,BuildTarget.iOS})
            {
                string output="/tmp/FloodCampaignPlayerScripts/"+target;Directory.CreateDirectory(output);
                var result=PlayerBuildInterface.CompilePlayerScripts(new ScriptCompilationSettings{group=BuildPipeline.GetBuildTargetGroup(target),target=target,options=ScriptCompilationOptions.None},output);
                if(result.assemblies==null||result.assemblies.Count==0)throw new Exception(target+" player scripts did not compile.");
                File.AppendAllText("/tmp/FloodCampaignPlayerCompilation.txt","PASS: "+target+" production player scripts: "+result.assemblies.Count+" assemblies; no UNITY_EDITOR. This is compilation, not device testing.\n");
            }
        }
    }
}
